using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfGamebookStore
{
    private readonly ILogger<EfGamebookStore> logger;

    [LoggerMessage(EventId = 5012, Level = LogLevel.Error, Message = "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}")]
    private partial void LogDatabaseFailure(Exception exception, string databaseOperation, int databaseErrorCode);
}
