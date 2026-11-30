using System.Data.Common;
using Gamebook.Domain.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfEntrySource
{
    private readonly ILogger<EfEntrySource> logger;

    internal EfEntrySource(EfEntryQueries storage, ILogger<EfEntrySource>? logger)
    {
        this.storage = storage;
        this.logger = logger ?? NullLogger<EfEntrySource>.Instance;
    }

    private ReaderError TranslateFailure(DbException exception, string operation)
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return new DatabaseFailure(exception.GetBaseException().Message);
    }

    [LoggerMessage(EventId = 5010, Level = LogLevel.Error, Message = "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}")]
    private partial void LogDatabaseFailure(Exception exception, string databaseOperation, int databaseErrorCode);
}
