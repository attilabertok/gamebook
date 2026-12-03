using System.Diagnostics.CodeAnalysis;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Gamebook.Domain.Foundation;

namespace Gamebook.Infrastructure.BookPreferences;

public sealed class DatabaseSelectionPreferenceStore : IDatabaseSelectionPreferenceStore
{
    private const string PreferenceFileName = "database-selection.v1.json";
    private static readonly TimeSpan MutexWaitTimeout = TimeSpan.FromSeconds(1);

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    private readonly IDatabaseSelectionPreferenceStorePath path;
    private readonly IDatabaseSelectionPreferenceStoreExclusiveAccess exclusiveAccess;
    private readonly IDatabaseSelectionPreferenceStoreFileSystem fileSystem;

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
        this.path = path;
        this.exclusiveAccess = exclusiveAccess;
        this.fileSystem = fileSystem;
    }

    public string? Load()
    {
        string? selection = null;

        try
        {
            exclusiveAccess.Execute(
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

        exclusiveAccess.Execute(
            () => SaveCore(databasePath));
    }

    private static bool IsMissingPreference(Exception exception) =>
        exception is FileNotFoundException or DirectoryNotFoundException;

    private static bool IsSupportedDatabasePath(string databasePath) =>
        DatabasePreferenceFile.TryNormalizeBookPath(databasePath, out _)
        && string.Equals(Path.GetExtension(databasePath), ".db", StringComparison.OrdinalIgnoreCase);

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    private string? LoadCore()
    {
        var preferencePath = path.PreferencePath;

        try
        {
            var preference = JsonSerializer.Deserialize<DatabaseSelectionPreference>(
                fileSystem.ReadAllText(preferencePath),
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
        catch (Exception exception) when (DatabasePreferenceFile.IsInvalidPreference(exception))
        {
        }

        DatabasePreferenceFile.DeleteSilently(fileSystem, preferencePath);
        return null;
    }

    private void SaveCore(string databasePath)
    {
        var preference = new DatabaseSelectionPreference(1, databasePath);
        DatabasePreferenceFile.WriteAtomically(fileSystem, path.PreferencePath, JsonSerializer.Serialize(preference, SerializerOptions));
    }

    private sealed record DatabaseSelectionPreference(int Version, string DatabasePath);

    internal sealed class PerUserNamedMutex(string scope = "DatabaseSelectionPreferenceStore.v1") : IDatabaseSelectionPreferenceStoreExclusiveAccess
    {
        public void Execute(Action action)
        {
            ArgumentNullException.ThrowIfNull(action);

            if (OperatingSystem.IsWindows())
            {
                ExecuteOnWindows(scope, action);
                return;
            }

            using var mutex = new Mutex(false, GetScopedName(Environment.UserName, scope));
            ExecuteWithMutex(mutex, action);
        }

        internal static string GetMutexName(string userSid, string scope = "DatabaseSelectionPreferenceStore.v1") =>
            $@"Global\{GetScopedName(userSid, scope)}";

        private static string GetScopedName(string userSid, string scope)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(userSid);
            var userHash = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(userSid)));

            return $"Gamebook.{scope}.{userHash}";
        }

        [SupportedOSPlatform("windows")]
        private static void ExecuteOnWindows(string scope, Action action)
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
                name: GetMutexName(userSid.Value, scope),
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
    }

    internal sealed class LocalAppDataPreferencePath(string fileName = PreferenceFileName, string? directory = null) : IDatabaseSelectionPreferenceStorePath
    {
        public string PreferencePath => Path.Combine(
            directory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Gamebook"),
            fileName);
    }
}
