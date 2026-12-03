using System.Security;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure.BookPreferences.RecentBooks;

public sealed partial class RecentBookHistory(IRecentBookStore store, ILogger<RecentBookHistory>? logger = null)
{
    public RecentBookHistory(RecentBookApplication application, ILogger<RecentBookHistory>? logger = null)
        : this(new RecentBookStore(application), logger)
    {
    }

    public string? SuggestedDirectory => Path.GetDirectoryName(Load().FirstOrDefault());

    public IReadOnlyList<string> Load()
    {
        try
        {
            return store.Load();
        }
        catch (Exception exception) when (IsPreferenceFailure(exception))
        {
            LogReadFailure();
            return [];
        }
    }

    public async Task ActivateAsync(string databasePath, Func<string, CancellationToken, Task> activateAsync, CancellationToken cancellationToken = default)
    {
        await activateAsync(databasePath, cancellationToken);
        try
        {
            store.Record(databasePath);
        }
        catch (Exception exception) when (IsPreferenceFailure(exception))
        {
            LogWriteFailure();
        }
    }

    private static bool IsPreferenceFailure(Exception exception) =>
        exception is IOException or InvalidDataException or UnauthorizedAccessException or SecurityException
            or TimeoutException or WaitHandleCannotBeOpenedException or ArgumentException or InvalidOperationException or NotSupportedException;
}
