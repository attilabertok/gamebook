using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.StartingEntry;

public sealed partial class EfGamebookStartEntryStore
{
    private readonly ILogger<EfGamebookStartEntryStore> logger;

    [LoggerMessage(EventId = 5011, Level = LogLevel.Error, Message = "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}")]
    private partial void LogDatabaseFailure(Exception exception, string databaseOperation, int databaseErrorCode);
}
