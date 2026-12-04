using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.BookFiles.Upgrades;

public sealed partial class GamebookDatabaseUpgradeService
{
    private readonly Func<SqliteConnection, CancellationToken, Task> migrate;
    private readonly Action<SqliteConnection, SqliteConnection> backup;

    public GamebookDatabaseUpgradeService(ILogger<GamebookDatabaseUpgradeService>? logger = null)
        : this(null, null, logger)
    {
    }

    internal GamebookDatabaseUpgradeService(
        Func<SqliteConnection, CancellationToken, Task>? migrate,
        Action<SqliteConnection, SqliteConnection>? backup = null,
        ILogger<GamebookDatabaseUpgradeService>? logger = null)
    {
        this.migrate = migrate ?? MigrateAsync;
        this.backup = backup ?? ((source, destination) => source.BackupDatabase(destination));
        this.logger = ResolveLogger(logger);
    }

    public Task<GamebookDatabaseValidationResultBase> PrepareForReaderAsync(string path, CancellationToken cancellationToken = default)
        => PrepareForReaderAsync(path, activePath: null, cancellationToken);

    public Task<GamebookDatabaseValidationResultBase> PrepareForReaderAsync(string path, string? activePath, CancellationToken cancellationToken = default)
        => PrepareAsync(new GamebookDatabaseSelection(path, GamebookDatabaseConsumer.Reader, activePath), cancellationToken);

    public Task<GamebookDatabaseValidationResultBase> PrepareForEditorAsync(string path, CancellationToken cancellationToken = default)
        => PrepareForEditorAsync(path, activePath: null, cancellationToken);

    public Task<GamebookDatabaseValidationResultBase> PrepareForEditorAsync(string path, string? activePath, CancellationToken cancellationToken = default)
        => PrepareAsync(new GamebookDatabaseSelection(path, GamebookDatabaseConsumer.Editor, activePath), cancellationToken);

    public Task<GamebookDatabaseValidationResultBase> PrepareForStartupAsync(string path, CancellationToken cancellationToken = default)
        => PrepareAsync(new GamebookDatabaseSelection(path, GamebookDatabaseConsumer.Editor), cancellationToken);

    internal async Task<GamebookDatabaseValidationResultBase> UpgradeAsync(
        GamebookDatabaseSelection selection,
        CancellationToken cancellationToken = default)
    {
        var path = selection.Path;
        var recovery = new UpgradeRecovery(path, GamebookDatabaseUpgradeStage.Ownership);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var owner = ExistingConnection(path, SqliteOpenMode.ReadWrite);
            await owner.OpenAsync(cancellationToken);
            AcquireOwnership(owner);
            if (GamebookDatabaseFileIdentity.FindOwnedSelectionConflict(owner, selection.ConflictPaths) is { } conflict)
            {
                return conflict;
            }

            var classification = await GamebookDatabaseValidator.ClassifyForUpgradeAsync(owner, path, cancellationToken);
            if (classification is GamebookDatabaseClassificationBase.Invalid invalid)
            {
                return new GamebookDatabaseValidationResultBase.Invalid(invalid.Error);
            }

            if (classification is GamebookDatabaseClassificationBase.Current)
            {
                return await GamebookDatabaseValidator.ValidateAsync(owner, path, selection.Consumer, cancellationToken);
            }

            recovery = recovery with { Stage = GamebookDatabaseUpgradeStage.Backup };
            cancellationToken.ThrowIfCancellationRequested();
            var verifiedBackup = await CreateVerifiedBackupAsync(owner, (GamebookDatabaseClassificationBase.Upgradeable)classification);
            recovery = recovery with { BackupPath = verifiedBackup };
            recovery = recovery with { BackupPath = PublishBackup(verifiedBackup, path) };
            cancellationToken.ThrowIfCancellationRequested();
            recovery = recovery with { Stage = GamebookDatabaseUpgradeStage.Migration };
            await migrate(owner, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            recovery = recovery with { Stage = GamebookDatabaseUpgradeStage.Validation };
            var result = await GamebookDatabaseValidator.ValidateAsync(owner, path, selection.Consumer, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (result is GamebookDatabaseValidationResultBase.Invalid failure)
            {
                return Failure(recovery, failure.Error.Message);
            }

            LogCompleted(path);
            return new GamebookDatabaseValidationResultBase.Valid(path) { BackupPath = recovery.BackupPath };
        }
        catch (OperationCanceledException exception) when (recovery.BackupPath is not null)
        {
            LogCanceled(path, recovery.Stage);
            throw new GamebookDatabaseUpgradeCanceledException(path, recovery.BackupPath, recovery.Stage, exception);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (recovery.Stage == GamebookDatabaseUpgradeStage.Backup && recovery.BackupPath is not null && cancellationToken.IsCancellationRequested)
        {
            LogFailure(path, recovery.Stage, exception);
            var cancellation = new OperationCanceledException("Backup publication failed during cancellation.", exception, cancellationToken);
            throw new GamebookDatabaseUpgradeCanceledException(path, recovery.BackupPath, recovery.Stage, cancellation);
        }
        catch (Exception exception)
        {
            return Failure(recovery, exception: exception);
        }
    }

    private static SqliteConnection ExistingConnection(string path, SqliteOpenMode mode) =>
        new(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = mode,
            Pooling = false,
            Cache = SqliteCacheMode.Private,
            DefaultTimeout = 1,
        }.ToString());

    private static void AcquireOwnership(SqliteConnection owner)
    {
        if (!Equals(Scalar(owner, "PRAGMA main.locking_mode=EXCLUSIVE"), "exclusive"))
        {
            throw new IOException("Could not set exclusive locking mode.");
        }

        // Setting the mode before the first database access retains the file lock after COMMIT.
        // EF's SQLite rebuilds must then be free to start and commit their own transactions.
        Scalar(owner, "BEGIN EXCLUSIVE");
        Scalar(owner, "COMMIT");
    }

    private static object? Scalar(SqliteConnection connection, string statement)
    {
        using var command = connection.CreateCommand();
        command.CommandText = statement;
        return command.ExecuteScalar();
    }

    private static async Task MigrateAsync(SqliteConnection owner, CancellationToken cancellationToken = default)
    {
        var options = new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite(owner).Options;
        await using var context = new GamebookDbContext(options);
        await context.Database.MigrateAsync(cancellationToken);
    }

    private Task<GamebookDatabaseValidationResultBase> PrepareAsync(
        GamebookDatabaseSelection selection,
        CancellationToken cancellationToken = default)
    {
        // SQLite executes its ADO.NET async methods synchronously. Keep all file access off the UI thread.
        return Task.Run(() => PrepareExistingAsync(selection, cancellationToken), cancellationToken);
    }

    private async Task<GamebookDatabaseValidationResultBase> PrepareExistingAsync(
        GamebookDatabaseSelection selection,
        CancellationToken cancellationToken = default)
    {
        if (GamebookDatabaseFileIdentity.FindSelectionConflict(selection.ConflictPaths) is { } conflict)
        {
            return conflict;
        }

        var classification = await GamebookDatabaseValidator.ClassifyForUpgradeAsync(selection.Path, cancellationToken);
        return classification switch
        {
            GamebookDatabaseClassificationBase.Upgradeable old => await UpgradeAsync(selection with { Path = old.DatabasePath }, cancellationToken),
            GamebookDatabaseClassificationBase.Invalid invalid => new GamebookDatabaseValidationResultBase.Invalid(invalid.Error),
            GamebookDatabaseClassificationBase.Current => await GamebookDatabaseValidator.ValidateAsync(selection.Path, selection.Consumer, cancellationToken),
            _ => throw new InvalidOperationException("Unknown Gamebook schema classification."),
        };
    }

    private GamebookDatabaseValidationResultBase.Invalid Failure(
        UpgradeRecovery recovery,
        string? detail = null,
        Exception? exception = null)
    {
        var (path, stage, backupPath) = recovery;
        LogFailure(path, stage, exception);
        var message = stage switch
        {
            GamebookDatabaseUpgradeStage.Ownership => $"Could not take exclusive access to '{path}'. Close other applications using this book and try again.",
            GamebookDatabaseUpgradeStage.Backup when backupPath is null => $"Could not create and verify a backup of '{path}'. Check free space and folder permissions, then try again.",
            GamebookDatabaseUpgradeStage.Backup => $"Could not publish the backup of '{path}' under its usual name. The verified copy is '{backupPath}'. Check folder permissions before retrying.",
            GamebookDatabaseUpgradeStage.Migration => $"Could not finish upgrading '{path}'. It may be partially upgraded. Open a copy of the pre-upgrade backup '{backupPath}' to recover.",
            _ => $"Could not validate the upgraded book '{path}'. {detail} The pre-upgrade backup is '{backupPath}'.",
        };
        return new(new GamebookDatabaseUpgradeFailed(path, backupPath, stage, message));
    }

    private sealed record UpgradeRecovery(string Path, GamebookDatabaseUpgradeStage Stage, string? BackupPath = null);
}
