using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Gamebook.Infrastructure.Persistence;

public sealed class DatabaseSelectionPreferenceStore : IDatabaseSelectionPreferenceStore
{
    private const string PreferenceFileName = "database-selection.v1.json";
    private static readonly TimeSpan MutexWaitTimeout = TimeSpan.FromSeconds(1);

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

        try
        {
            _exclusiveAccess.Execute(
                () => selection = LoadCore());
        }
        catch (TimeoutException)
        {
            return null;
        }

        return selection;
    }

    public void Save(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        if (!IsSupportedDatabasePath(databasePath))
        {
            throw new ArgumentException(
                "The database path must be a well-formed absolute path with a .db extension.",
                nameof(databasePath));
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
                } && IsSupportedDatabasePath(databasePath))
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

    private static bool IsSupportedDatabasePath(string databasePath)
    {
        try
        {
            var fullPath = Path.GetFullPath(databasePath);

            return Path.IsPathFullyQualified(databasePath)
                && HasValidPathSegments(fullPath)
                && string.Equals(
                    Path.GetExtension(databasePath),
                    ".db",
                    StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (
            exception is ArgumentException
                or NotSupportedException)
        {
            return false;
        }
    }

    private static bool HasValidPathSegments(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath);

        return root is not null
            && fullPath[root.Length..]
                .Split(
                    [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                    StringSplitOptions.RemoveEmptyEntries)
                .All(segment => segment.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
    }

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

    internal sealed class PerUserNamedMutex : IDatabaseSelectionPreferenceStoreExclusiveAccess
    {
        public void Execute(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);

            if (OperatingSystem.IsWindows())
            {
                ExecuteOnWindows(action);
                return;
            }

            using var mutex = new Mutex(false, GetNonWindowsMutexName());
            ExecuteWithMutex(mutex, action);
        }

        [SupportedOSPlatform("windows")]
        private static void ExecuteOnWindows(Action action)
        {
            using var identity = WindowsIdentity.GetCurrent();
            var userSid = identity.User
                ?? throw new InvalidOperationException("The current Windows user has no security identifier.");
            var security = new MutexSecurity();
            security.AddAccessRule(
                new MutexAccessRule(
                    userSid,
                    MutexRights.FullControl,
                    AccessControlType.Allow));
            using var mutex = MutexAcl.Create(
                initiallyOwned: false,
                name: GetMutexName(userSid.Value),
                createdNew: out _,
                mutexSecurity: security);
            ExecuteWithMutex(mutex, action);
        }

        private static void ExecuteWithMutex(Mutex mutex, Action action)
        {
            var ownsMutex = false;

            try
            {
                try
                {
                    ownsMutex = mutex.WaitOne(MutexWaitTimeout);

                    if (!ownsMutex)
                    {
                        throw new TimeoutException(
                            $"Timed out waiting {MutexWaitTimeout} for database selection preference access.");
                    }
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

        internal static string GetMutexName(string userSid)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(userSid);
            var userHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(userSid)));

            return $@"Global\Gamebook.DatabaseSelectionPreferenceStore.v1.{userHash}";
        }

        private static string GetNonWindowsMutexName()
        {
            var userHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(Environment.UserName)));

            return $"Gamebook.DatabaseSelectionPreferenceStore.v1.{userHash}";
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
