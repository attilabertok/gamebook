using System.Data.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfCharacterSource
{
    private readonly ILogger<EfCharacterSource> logger = logger ?? NullLogger<EfCharacterSource>.Instance;

    private void LogCharacterLoadFailure(DbException exception) => CharacterLoadFailed(exception, DatabaseDiagnosticCode.From(exception));

    [LoggerMessage(EventId = 5013, Level = LogLevel.Error, Message = "Loading character palette failed with database code {DatabaseErrorCode}")]
    private partial void CharacterLoadFailed(Exception exception, int databaseErrorCode);
}
