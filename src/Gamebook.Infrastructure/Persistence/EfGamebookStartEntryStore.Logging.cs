using System.Data.Common;
using System.Runtime.CompilerServices;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfGamebookStartEntryStore
{
    private readonly ILogger<EfGamebookStartEntryStore> logger = logger ?? NullLogger<EfGamebookStartEntryStore>.Instance;

    private Result<T, ReaderError> DatabaseFailure<T>(DbException exception, [CallerMemberName] string operation = "")
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return CreateDatabaseFailure<T>(exception);
    }

    [LoggerMessage(EventId = 5011, Level = LogLevel.Error, Message = "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}")]
    private partial void LogDatabaseFailure(Exception exception, string databaseOperation, int databaseErrorCode);
}
