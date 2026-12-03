using GameBook.Common.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.BookFiles.Creation;

public sealed partial class GamebookDatabaseCreator
{
    private readonly ILogger<GamebookDatabaseCreator> logger;

    private static ILogger<GamebookDatabaseCreator> ResolveLogger(ILogger<GamebookDatabaseCreator>? logger) => logger ?? NullLogger<GamebookDatabaseCreator>.Instance;

    private void LogDatabaseCreated(string databasePath) => DatabaseCreated(LogIdentifier.Fingerprint(Path.GetFullPath(databasePath)));

    [LoggerMessage(EventId = 5020, Level = LogLevel.Information, Message = "Book database created: {BookId}")]
    private partial void DatabaseCreated(string bookId);

    [LoggerMessage(EventId = 5021, Level = LogLevel.Error, Message = "Book database creation failed")]
    private partial void LogDatabaseCreationFailed(Exception exception);
}
