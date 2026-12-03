using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gamebook.Infrastructure.BookPreferences.RecentBooks;

public sealed class RecentBookStore : IRecentBookStore
{
    private const int MaximumPaths = 5;
    private const int FormatVersion = 1;

    // History compares path spellings without looking up aliases or symbolic links.
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    private readonly IDatabaseSelectionPreferenceStorePath path;
    private readonly IDatabaseSelectionPreferenceStoreExclusiveAccess exclusiveAccess;
    private readonly IDatabaseSelectionPreferenceStoreFileSystem fileSystem;

    public RecentBookStore(RecentBookApplication application)
        : this(application, null)
    {
    }

    internal RecentBookStore(
        RecentBookApplication application,
        string? preferenceDirectory,
        IDatabaseSelectionPreferenceStoreExclusiveAccess? exclusiveAccess = null,
        IDatabaseSelectionPreferenceStoreFileSystem? fileSystem = null)
    {
        var scope = application switch
        {
            RecentBookApplication.Reader => "reader",
            RecentBookApplication.Editor => "editor",
            _ => throw new ArgumentOutOfRangeException(nameof(application)),
        };
        path = new DatabaseSelectionPreferenceStore.LocalAppDataPreferencePath($"recent-books.{scope}.v1.json", preferenceDirectory);
        this.exclusiveAccess = exclusiveAccess ?? new DatabaseSelectionPreferenceStore.PerUserNamedMutex($"RecentBooks.{scope}.v1");
        this.fileSystem = fileSystem ?? new PhysicalPreferenceFileSystem();
    }

    public IReadOnlyList<string> Load()
    {
        IReadOnlyList<string> paths = [];
        exclusiveAccess.Execute(() => paths = Read(path.PreferencePath));
        return paths;
    }

    public void Record(string databasePath)
    {
        if (!DatabasePreferenceFile.TryNormalizeBookPath(databasePath, out var normalized))
        {
            throw new ArgumentException("The book path must be a well-formed absolute file path.", nameof(databasePath));
        }

        exclusiveAccess.Execute(() =>
        {
            var preferencePath = path.PreferencePath;
            var paths = Read(preferencePath)
                .Where(previous => !PathComparer.Equals(previous, normalized))
                .Prepend(normalized)
                .Take(MaximumPaths)
                .ToList();
            var contents = JsonSerializer.Serialize(new History(FormatVersion, paths), SerializerOptions);
            DatabasePreferenceFile.WriteAtomically(fileSystem, preferencePath, contents);
        });
    }

    private List<string> Read(string preferencePath)
    {
        if (!Path.IsPathFullyQualified(preferencePath))
        {
            throw new IOException("The user preference directory is unavailable.");
        }

        History? history;
        try
        {
            history = JsonSerializer.Deserialize<History>(fileSystem.ReadAllText(preferencePath), SerializerOptions);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return [];
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("The recent books preference is malformed.", exception);
        }

        if (history is not { Version: FormatVersion, Paths.Count: <= MaximumPaths })
        {
            throw new InvalidDataException("The recent books preference has an unsupported format.");
        }

        var normalizedPaths = new List<string>();
        foreach (var item in history.Paths)
        {
            if (!DatabasePreferenceFile.TryNormalizeBookPath(item, out var normalized) || normalizedPaths.Contains(normalized, PathComparer))
            {
                throw new InvalidDataException("The recent books preference contains invalid paths.");
            }

            normalizedPaths.Add(normalized);
        }

        return normalizedPaths;
    }

    private sealed record History(int Version, List<string> Paths);
}
