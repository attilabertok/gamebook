using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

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

    public Task<GamebookDatabaseValidationResult> PrepareForReaderAsync(string path, CancellationToken ct = default)
        => PrepareForReaderAsync(path, activePath: null, ct);

    public Task<GamebookDatabaseValidationResult> PrepareForReaderAsync(string path, string? activePath, CancellationToken ct)
        => PrepareAsync(path, GamebookDatabaseConsumer.Reader, activePath, ct);

    public Task<GamebookDatabaseValidationResult> PrepareForEditorAsync(string path, CancellationToken ct = default)
        => PrepareForEditorAsync(path, activePath: null, ct);

    public Task<GamebookDatabaseValidationResult> PrepareForEditorAsync(string path, string? activePath, CancellationToken ct)
        => PrepareAsync(path, GamebookDatabaseConsumer.Editor, activePath, ct);

    public Task<GamebookDatabaseValidationResult> PrepareForStartupAsync(string path, CancellationToken ct = default)
        => PrepareAsync(path, GamebookDatabaseConsumer.Editor, activePath: null, ct);

    internal async Task<GamebookDatabaseValidationResult> UpgradeAsync(
        GamebookDatabaseClassification.Upgradeable candidate,
        GamebookDatabaseConsumer consumer,
        CancellationToken ct,
        string? activePath = null)
    {
        var path = candidate.DatabasePath;
        var stage = GamebookDatabaseUpgradeStage.Ownership;
        string? backupPath = null;
        try
        {
            ct.ThrowIfCancellationRequested();
            await using var owner = ExistingConnection(path, SqliteOpenMode.ReadWrite);
            await owner.OpenAsync(ct);
            AcquireOwnership(owner);
            if (GamebookDatabaseFileIdentity.FindOwnedSelectionConflict(owner, path, activePath) is { } conflict)
            {
                return conflict;
            }

            var classification = await GamebookDatabaseValidator.ClassifyForUpgradeAsync(owner, path, ct);
            if (classification is GamebookDatabaseClassification.Invalid invalid)
            {
                return new GamebookDatabaseValidationResult.Invalid(invalid.Error);
            }

            if (classification is GamebookDatabaseClassification.Current)
            {
                return await GamebookDatabaseValidator.ValidateAsync(owner, path, consumer, ct);
            }

            stage = GamebookDatabaseUpgradeStage.Backup;
            ct.ThrowIfCancellationRequested();
            backupPath = await CreateVerifiedBackupAsync(owner, (GamebookDatabaseClassification.Upgradeable)classification);
            backupPath = PublishBackup(backupPath, path);
            ct.ThrowIfCancellationRequested();
            stage = GamebookDatabaseUpgradeStage.Migration;
            await migrate(owner, ct);
            ct.ThrowIfCancellationRequested();
            stage = GamebookDatabaseUpgradeStage.Validation;
            var result = await GamebookDatabaseValidator.ValidateAsync(owner, path, consumer, ct);
            ct.ThrowIfCancellationRequested();
            if (result is GamebookDatabaseValidationResult.Invalid failure)
            {
                return Failure(path, backupPath, stage, failure.Error.Message);
            }

            LogCompleted(path);
            return new GamebookDatabaseValidationResult.Valid(path) { BackupPath = backupPath };
        }
        catch (OperationCanceledException exception) when (backupPath is not null)
        {
            LogCanceled(path, stage);
            throw new GamebookDatabaseUpgradeCanceledException(path, backupPath, stage, exception);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (stage == GamebookDatabaseUpgradeStage.Backup && backupPath is not null && ct.IsCancellationRequested)
        {
            LogFailure(path, stage, exception);
            var cancellation = new OperationCanceledException("Backup publication failed during cancellation.", exception, ct);
            throw new GamebookDatabaseUpgradeCanceledException(path, backupPath, stage, cancellation);
        }
        catch (Exception exception)
        {
            return Failure(path, backupPath, stage, exception: exception);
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

    private static async Task MigrateAsync(SqliteConnection owner, CancellationToken ct)
    {
        var options = new DbContextOptionsBuilder<GamebookDbContext>().UseSqlite(owner).Options;
        await using var context = new GamebookDbContext(options);
        await context.Database.MigrateAsync(ct);
    }

    private Task<GamebookDatabaseValidationResult> PrepareAsync(
        string path,
        GamebookDatabaseConsumer consumer,
        string? activePath,
        CancellationToken ct)
    {
        // SQLite executes its ADO.NET async methods synchronously. Keep all file access off the UI thread.
        return Task.Run(() => PrepareExistingAsync(path, consumer, activePath, ct), ct);
    }

    private async Task<GamebookDatabaseValidationResult> PrepareExistingAsync(
        string path,
        GamebookDatabaseConsumer consumer,
        string? activePath,
        CancellationToken ct)
    {
        if (GamebookDatabaseFileIdentity.FindSelectionConflict(path, activePath) is { } conflict)
        {
            return conflict;
        }

        var classification = await GamebookDatabaseValidator.ClassifyForUpgradeAsync(path, ct);
        return classification switch
        {
            GamebookDatabaseClassification.Upgradeable old => await UpgradeAsync(old, consumer, ct, activePath),
            GamebookDatabaseClassification.Invalid invalid => new GamebookDatabaseValidationResult.Invalid(invalid.Error),
            GamebookDatabaseClassification.Current => await GamebookDatabaseValidator.ValidateAsync(path, consumer, ct),
            _ => throw new InvalidOperationException("Unknown Gamebook schema classification."),
        };
    }

    private GamebookDatabaseValidationResult.Invalid Failure(
        string path,
        string? backupPath,
        GamebookDatabaseUpgradeStage stage,
        string? detail = null,
        Exception? exception = null)
    {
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
}
