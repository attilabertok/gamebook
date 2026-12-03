using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfEntrySource
{
    private readonly ILogger<EfEntrySource> logger;

    [LoggerMessage(EventId = 5010, Level = LogLevel.Error, Message = "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}")]
    private partial void LogDatabaseFailure(Exception exception, string databaseOperation, int databaseErrorCode);
}
