using System.Data.Common;
using System.Runtime.CompilerServices;
using Gamebook.Domain.Foundation;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Persistence;

internal static class DatabaseOperation
{
    public static async Task<Result<T, TError>> HandleFailure<T, TError>(
        Task<Result<T, TError>> result,
        Func<DbException, string, TError> translate,
        Func<DbUpdateException, DbException?>? updateCause = null,
        [CallerMemberName] string operation = "")
    {
        try
        {
            return await result;
        }
        catch (DbException exception)
        {
            return Result<T, TError>.Failure(translate(exception, operation));
        }
        catch (DbUpdateException exception) when (updateCause?.Invoke(exception) is { } cause)
        {
            return Result<T, TError>.Failure(translate(cause, operation));
        }
    }

    public static DbException? InnerCause(DbUpdateException exception) => exception.InnerException as DbException;

    public static DbException? RootCause(DbUpdateException exception) => exception.GetBaseException() as DbException;
}
