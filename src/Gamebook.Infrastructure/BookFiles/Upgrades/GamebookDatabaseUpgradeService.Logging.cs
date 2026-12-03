using GameBook.Common.Logging;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.BookFiles.Upgrades;

public sealed partial class GamebookDatabaseUpgradeService
{
    private readonly ILogger<GamebookDatabaseUpgradeService> logger;

    private static ILogger<GamebookDatabaseUpgradeService> ResolveLogger(ILogger<GamebookDatabaseUpgradeService>? logger)
        => logger ?? NullLogger<GamebookDatabaseUpgradeService>.Instance;

    private void LogCompleted(string path) => UpgradeCompleted(LogIdentifier.Fingerprint(Path.GetFullPath(path)));

    private void LogFailure(string path, GamebookDatabaseUpgradeStage stage, Exception? exception)
    {
        var bookId = LogIdentifier.Fingerprint(Path.GetFullPath(path));
        if (exception is null or SqliteException { SqliteErrorCode: 5 or 6 })
        {
            UpgradeRejected(bookId, stage.ToString(), exception);
        }
        else
        {
            UpgradeFailed(bookId, stage.ToString(), exception);
        }
    }

    private void LogCanceled(string path, GamebookDatabaseUpgradeStage stage) => UpgradeCanceled(LogIdentifier.Fingerprint(Path.GetFullPath(path)), stage.ToString());

    [LoggerMessage(EventId = 5030, Level = LogLevel.Information, Message = "Book database upgraded: {BookId}")]
    private partial void UpgradeCompleted(string bookId);

    [LoggerMessage(EventId = 5031, Level = LogLevel.Error, Message = "Book database upgrade failed during {DatabaseOperation}: {BookId}")]
    private partial void UpgradeFailed(string bookId, string databaseOperation, Exception exception);

    [LoggerMessage(EventId = 5032, Level = LogLevel.Information, Message = "Book database upgrade canceled during {DatabaseOperation}: {BookId}")]
    private partial void UpgradeCanceled(string bookId, string databaseOperation);

    [LoggerMessage(EventId = 5033, Level = LogLevel.Warning, Message = "Book database upgrade rejected during {DatabaseOperation}: {BookId}")]
    private partial void UpgradeRejected(string bookId, string databaseOperation, Exception? exception);
}
