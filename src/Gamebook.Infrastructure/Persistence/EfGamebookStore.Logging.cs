using System.Data.Common;
using System.Runtime.CompilerServices;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Foundation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Persistence;

public sealed partial class EfGamebookStore
{
    private readonly ILogger<EfGamebookStore> logger = logger ?? NullLogger<EfGamebookStore>.Instance;

    private Result<T, EditorError> DatabaseFailure<T>(DbException exception, [CallerMemberName] string operation = "")
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return CreateDatabaseFailure<T>(exception);
    }

    [LoggerMessage(EventId = 5012, Level = LogLevel.Error, Message = "Database operation {DatabaseOperation} failed with code {DatabaseErrorCode}")]
    private partial void LogDatabaseFailure(Exception exception, string databaseOperation, int databaseErrorCode);
}
