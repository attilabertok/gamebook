using System.Data.Common;
using Gamebook.Domain.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfCharacterSource
{
    private readonly ILogger<EfCharacterSource> logger;

    internal EfCharacterSource(EfCharacterQueries storage, ILogger<EfCharacterSource>? logger)
    {
        this.storage = storage;
        this.logger = logger ?? NullLogger<EfCharacterSource>.Instance;
    }

    private ReaderError TranslateFailure(DbException exception, string operation)
    {
        CharacterLoadFailed(exception, DatabaseDiagnosticCode.From(exception));
        return new DatabaseFailure(exception.GetBaseException().Message);
    }

    [LoggerMessage(EventId = 5013, Level = LogLevel.Error, Message = "Loading character palette failed with database code {DatabaseErrorCode}")]
    private partial void CharacterLoadFailed(Exception exception, int databaseErrorCode);
}
