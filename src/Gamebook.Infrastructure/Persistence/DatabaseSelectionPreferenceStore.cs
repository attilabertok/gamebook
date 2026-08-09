using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gamebook.Infrastructure.Persistence;

public sealed class DatabaseSelectionPreferenceStore : IDatabaseSelectionPreferenceStore
{
    private const string PreferenceFileName = "database-selection.v1.json";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    private readonly IDatabaseSelectionPreferenceStorePath _path;
    private readonly IDatabaseSelectionPreferenceStoreExclusiveAccess _exclusiveAccess;
    private readonly IDatabaseSelectionPreferenceStoreFileSystem _fileSystem;

    public DatabaseSelectionPreferenceStore()
        : this(
            new LocalAppDataPreferencePath(),
            new PerUserNamedMutex(),
            new PhysicalPreferenceFileSystem())
    {
    }

    internal DatabaseSelectionPreferenceStore(
        IDatabaseSelectionPreferenceStorePath path,
        IDatabaseSelectionPreferenceStoreExclusiveAccess exclusiveAccess,
        IDatabaseSelectionPreferenceStoreFileSystem fileSystem)
    {
        _path = path;
        _exclusiveAccess = exclusiveAccess;
        _fileSystem = fileSystem;
    }

    public string? Load()
    {
        string? selection = null;

        _exclusiveAccess.Execute(
            () => selection = LoadCore());

        return selection;
    }

    public void Save(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        if (!Path.IsPathFullyQualified(databasePath))
        {
            throw new ArgumentException("The database path must be absolute.", nameof(databasePath));
        }

        _exclusiveAccess.Execute(
            () => SaveCore(databasePath));
    }

    private string? LoadCore()
    {
        var preferencePath = _path.PreferencePath;

        try
        {
            var preference = JsonSerializer.Deserialize<DatabaseSelectionPreference>(
                _fileSystem.ReadAllText(preferencePath),
                SerializerOptions);

            if (preference is
                {
                    Version: 1,
                    DatabasePath: { Length: > 0 } databasePath
                } &&
                Path.IsPathFullyQualified(databasePath))
            {
                return databasePath;
            }
        }
        catch (Exception exception) when (IsMissingPreference(exception))
        {
            return null;
        }
        catch (Exception exception) when (IsInvalidPreference(exception))
        {
        }

        DeletePreferenceSilently(preferencePath);
        return null;
    }

    private void SaveCore(string databasePath)
    {
        var preferencePath = _path.PreferencePath;
        var directoryPath = Path.GetDirectoryName(preferencePath)
            ?? throw new InvalidOperationException("The preference path must have a parent directory.");
        var temporaryPath = Path.Combine(
            directoryPath,
            $".{PreferenceFileName}.{Guid.NewGuid():N}.tmp");

        _fileSystem.CreateDirectory(directoryPath);

        try
        {
            var preference = new DatabaseSelectionPreference(1, databasePath);
            _fileSystem.WriteAllText(
                temporaryPath,
                JsonSerializer.Serialize(preference, SerializerOptions));
            _fileSystem.ReplaceAtomically(temporaryPath, preferencePath);
        }
        finally
        {
            DeletePreferenceSilently(temporaryPath);
        }
    }

    private void DeletePreferenceSilently(string preferencePath)
    {
        try
        {
            _fileSystem.DeleteFile(preferencePath);
        }
        catch (Exception exception) when (IsInvalidPreference(exception))
        {
        }
    }

    private static bool IsMissingPreference(Exception exception) =>
        exception is FileNotFoundException or DirectoryNotFoundException;

    private static bool IsInvalidPreference(Exception exception) =>
        exception is IOException
            or UnauthorizedAccessException
            or JsonException
            or ArgumentException
            or NotSupportedException;

    private sealed record DatabaseSelectionPreference(int Version, string DatabasePath);

    private sealed class LocalAppDataPreferencePath : IDatabaseSelectionPreferenceStorePath
    {
        public string PreferencePath =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Gamebook",
                PreferenceFileName);
    }

    private sealed class PerUserNamedMutex : IDatabaseSelectionPreferenceStoreExclusiveAccess
    {
        public void Execute(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);

            using var mutex = new Mutex(false, GetMutexName());
            var ownsMutex = false;

            try
            {
                try
                {
                    ownsMutex = mutex.WaitOne();
                }
                catch (AbandonedMutexException)
                {
                    ownsMutex = true;
                }

                action();
            }
            finally
            {
                if (ownsMutex)
                {
                    mutex.ReleaseMutex();
                }
            }
        }

        private static string GetMutexName()
        {
            var userIdentity = string.Concat(
                Environment.UserDomainName,
                "\\",
                Environment.UserName);
            var userHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(userIdentity)));

            return $@"Local\Gamebook.DatabaseSelectionPreferenceStore.v1.{userHash}";
        }
    }
}

internal interface IDatabaseSelectionPreferenceStorePath
{
    string PreferencePath { get; }
}

internal interface IDatabaseSelectionPreferenceStoreExclusiveAccess
{
    void Execute(Action action);
}

internal interface IDatabaseSelectionPreferenceStoreFileSystem
{
    string ReadAllText(string path);

    void CreateDirectory(string path);

    void WriteAllText(string path, string contents);

    void ReplaceAtomically(string temporaryPath, string destinationPath);

    void DeleteFile(string path);
}

internal sealed class PhysicalPreferenceFileSystem : IDatabaseSelectionPreferenceStoreFileSystem
{
    public string ReadAllText(string path) => File.ReadAllText(path);

    public void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public void WriteAllText(string path, string contents) => File.WriteAllText(path, contents);

    public void ReplaceAtomically(string temporaryPath, string destinationPath)
    {
        if (File.Exists(destinationPath))
        {
            File.Replace(temporaryPath, destinationPath, destinationBackupFileName: null);
            return;
        }

        File.Move(temporaryPath, destinationPath);
    }

    public void DeleteFile(string path) => File.Delete(path);
}
