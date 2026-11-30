using System.Data.Common;
using Gamebook.Application.Authoring.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfGamebookStore
{
    private readonly ILogger<EfGamebookStore> logger;

    internal EfGamebookStore(EfAuthoringPersistence storage, ILogger<EfGamebookStore>? logger)
    {
        this.storage = storage;
        this.logger = logger ?? NullLogger<EfGamebookStore>.Instance;
    }

    private EditorError TranslateFailure(DbException exception, string operation)
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return new EditorDatabaseFailure(exception.GetBaseException().Message);
    }

    [LoggerMessage(EventId = 5012, Level = LogLevel.Error, Message = "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}")]
    private partial void LogDatabaseFailure(Exception exception, string databaseOperation, int databaseErrorCode);
}
