using System.Data.Common;
using Microsoft.Data.Sqlite;

namespace Gamebook.Infrastructure.Persistence;

internal static class DatabaseDiagnosticCode
{
    public static int From(DbException exception) =>
        exception is SqliteException sqlite ? sqlite.SqliteErrorCode : exception.ErrorCode;
}
