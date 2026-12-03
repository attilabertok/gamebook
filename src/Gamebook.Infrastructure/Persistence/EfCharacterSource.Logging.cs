using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfCharacterSource
{
    private readonly ILogger<EfCharacterSource> logger;

    [LoggerMessage(EventId = 5013, Level = LogLevel.Error, Message = "Loading character palette failed with database code {DatabaseErrorCode}")]
    private partial void CharacterLoadFailed(Exception exception, int databaseErrorCode);
}
