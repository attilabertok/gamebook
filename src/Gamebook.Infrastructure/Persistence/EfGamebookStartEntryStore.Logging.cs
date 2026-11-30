using System.Data.Common;
using Gamebook.Domain.Errors;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfGamebookStartEntryStore
{
    private readonly ILogger<EfGamebookStartEntryStore> logger;

    internal EfGamebookStartEntryStore(EfStartEntryPersistence storage, ILogger<EfGamebookStartEntryStore>? logger)
    {
        this.storage = storage;
        this.logger = logger ?? NullLogger<EfGamebookStartEntryStore>.Instance;
    }

    private ReaderError TranslateFailure(DbException exception, string operation)
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return new DatabaseFailure(exception.GetBaseException().Message);
    }

    [LoggerMessage(EventId = 5011, Level = LogLevel.Error, Message = "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}")]
    private partial void LogDatabaseFailure(Exception exception, string databaseOperation, int databaseErrorCode);
}
