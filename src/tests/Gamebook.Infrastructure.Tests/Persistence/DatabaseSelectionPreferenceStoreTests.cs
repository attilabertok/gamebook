using System.Collections.Concurrent;
using System.Text.Json;
using Gamebook.Infrastructure.Persistence;

namespace Gamebook.Infrastructure.Tests.Persistence;

public sealed class DatabaseSelectionPreferenceStoreTests : IDisposable
{
    private readonly string _preferenceDirectory;
    private readonly string _preferencePath;

    public DatabaseSelectionPreferenceStoreTests()
    {
        _preferenceDirectory = Path.Combine(
            AppContext.BaseDirectory,
            nameof(DatabaseSelectionPreferenceStoreTests),
            Guid.NewGuid().ToString("N"));
        _preferencePath = Path.Combine(_preferenceDirectory, "database-selection.v1.json");
    }

    [Fact]
    public void Load_when_preference_is_missing_returns_no_selection()
    {
        var store = CreateStore();

        var selection = store.Load();

        Assert.Null(selection);
    }

    [Fact]
    public void Save_then_load_persists_an_absolute_database_path()
    {
        var expected = Path.Combine(_preferenceDirectory, "story.db");
        var store = CreateStore();

        store.Save(expected);

        Assert.Equal(expected, store.Load());
        using var document = JsonDocument.Parse(File.ReadAllText(_preferencePath));
        Assert.Equal(1, document.RootElement.GetProperty("version").GetInt32());
        Assert.Equal(expected, document.RootElement.GetProperty("databasePath").GetString());
        Assert.Equal(2, document.RootElement.EnumerateObject().Count());
    }

    [Fact]
    public void Save_rejects_a_relative_database_path()
    {
        var store = CreateStore();

        Assert.Throws<ArgumentException>(() => store.Save("story.db"));
    }

    [Fact]
    public void Save_rejects_a_malformed_database_path()
    {
        var files = new InMemoryPreferenceFileSystem();
        var store = CreateStore(files);
        var malformedPath = Path.Combine(_preferenceDirectory, "story\0.db");

        Assert.Throws<ArgumentException>(() => store.Save(malformedPath));
        Assert.Empty(files.StoredPaths);
    }

    [Theory]
    [InlineData("story")]
    [InlineData("story.sqlite")]
    [InlineData("story.dbx")]
    [InlineData("story?.db")]
    public void Save_rejects_an_invalid_absolute_database_path(string fileName)
    {
        var store = CreateStore();
        var invalidPath = Path.Combine(_preferenceDirectory, fileName);

        Assert.Throws<ArgumentException>(() => store.Save(invalidPath));
    }

    [Fact]
    public void Save_accepts_an_absolute_path_with_an_uppercase_db_extension()
    {
        var expected = Path.Combine(_preferenceDirectory, "story.DB");
        var store = CreateStore();

        store.Save(expected);

        Assert.Equal(expected, store.Load());
    }

    [Fact]
    public void Save_replaces_an_existing_physical_preference()
    {
        var store = CreateStore();
        var first = Path.Combine(_preferenceDirectory, "first.db");
        var second = Path.Combine(_preferenceDirectory, "second.db");

        store.Save(first);
        store.Save(second);

        Assert.Equal(second, store.Load());
        Assert.Empty(Directory.GetFiles(_preferenceDirectory, "*.tmp"));
    }

    [Fact]
    public void Load_when_preference_is_corrupt_deletes_it_and_returns_no_selection()
    {
        Directory.CreateDirectory(_preferenceDirectory);
        File.WriteAllText(_preferencePath, "{not json");
        var store = CreateStore();

        var selection = store.Load();

        Assert.Null(selection);
        Assert.False(File.Exists(_preferencePath));
    }

    [Theory]
    [InlineData("story")]
    [InlineData("story.sqlite")]
    [InlineData("story.dbx")]
    public void Load_when_preference_contains_an_unsupported_absolute_database_path_deletes_it_and_returns_no_selection(
        string fileName)
    {
        var persistedPath = Path.Combine(_preferenceDirectory, fileName);
        Directory.CreateDirectory(_preferenceDirectory);
        File.WriteAllText(
            _preferencePath,
            JsonSerializer.Serialize(new { version = 1, databasePath = persistedPath }));
        var store = CreateStore();

        var selection = store.Load();

        Assert.Null(selection);
        Assert.False(File.Exists(_preferencePath));
    }

    [Fact]
    public void Load_when_preference_is_inaccessible_deletes_it_and_returns_no_selection()
    {
        var files = new UnreadablePreferenceFileSystem(_preferencePath);
        var store = CreateStore(files);

        var selection = store.Load();

        Assert.Null(selection);
        Assert.Equal(1, files.DeleteAttempts);
    }

    [Fact]
    public void Load_when_exclusive_access_times_out_returns_no_selection()
    {
        var store = CreateStore(access: new TimingOutExclusiveAccess());

        Assert.Null(store.Load());
    }

    [Fact]
    public void Save_replaces_the_preference_from_a_same_directory_temporary_file()
    {
        var files = new InMemoryPreferenceFileSystem();
        var store = CreateStore(files);
        var first = Path.Combine(_preferenceDirectory, "first.db");
        var second = Path.Combine(_preferenceDirectory, "second.db");

        store.Save(first);
        store.Save(second);

        Assert.Equal(2, files.AtomicReplacementCount);
        Assert.All(
            files.TemporaryPaths,
            temporaryPath => Assert.Equal(
                _preferenceDirectory,
                Path.GetDirectoryName(temporaryPath)));
        Assert.Equal(second, store.Load());
    }

    [Fact]
    public void Save_when_atomic_replacement_fails_retains_existing_preference_and_removes_staging()
    {
        var files = new InMemoryPreferenceFileSystem();
        var store = CreateStore(files);
        var existing = Path.Combine(_preferenceDirectory, "existing.db");
        var replacement = Path.Combine(_preferenceDirectory, "replacement.db");
        store.Save(existing);
        files.FailNextAtomicReplacement = true;

        Assert.Throws<IOException>(() => store.Save(replacement));

        Assert.Equal(existing, store.Load());
        Assert.Empty(files.StagingPaths);
    }

    [Fact]
    public async Task Concurrent_writers_are_serialized()
    {
        var files = new InMemoryPreferenceFileSystem();
        var access = new TrackingExclusiveAccess();
        var store = CreateStore(files, access);
        var paths = Enumerable.Range(0, 8)
            .Select(index => Path.Combine(_preferenceDirectory, $"story-{index}.db"))
            .ToArray();
        using var start = new ManualResetEventSlim();

        var writes = paths.Select(
                path => Task.Run(
                    () =>
                    {
                        start.Wait();
                        store.Save(path);
                    }))
            .ToArray();

        start.Set();
        await Task.WhenAll(writes);

        Assert.Equal(1, access.MaximumConcurrentExecutions);
        Assert.Contains(store.Load(), paths);
    }

    [Fact]
    public void Per_user_mutex_name_uses_a_global_namespace_and_stable_user_specific_suffix()
    {
        var firstUserName = DatabaseSelectionPreferenceStore.PerUserNamedMutex.GetMutexName(
            "S-1-5-21-100-200-300-400");
        var sameUserName = DatabaseSelectionPreferenceStore.PerUserNamedMutex.GetMutexName(
            "S-1-5-21-100-200-300-400");
        var otherUserName = DatabaseSelectionPreferenceStore.PerUserNamedMutex.GetMutexName(
            "S-1-5-21-500-600-700-800");

        Assert.StartsWith(@"Global\Gamebook.DatabaseSelectionPreferenceStore.v1.", firstUserName);
        Assert.Equal(firstUserName, sameUserName);
        Assert.NotEqual(firstUserName, otherUserName);
        Assert.DoesNotContain("S-1-5-21-100-200-300-400", firstUserName, StringComparison.Ordinal);
    }

    [Fact]
    public void Per_user_mutex_releases_exclusive_access_when_the_action_fails()
    {
        var exclusiveAccess = CreateProductionMutex();

        Assert.Throws<InvalidOperationException>(
            () => exclusiveAccess.Execute(() => throw new InvalidOperationException("expected")));

        var executed = false;
        exclusiveAccess.Execute(() => executed = true);

        Assert.True(executed);
    }

    [Fact]
    public void Per_user_mutex_grants_its_owner_access_to_an_existing_mutex()
    {
        var firstMutex = CreateProductionMutex();
        var secondMutex = CreateProductionMutex();
        var secondActionExecuted = false;

        firstMutex.Execute(
            () => secondMutex.Execute(() => secondActionExecuted = true));

        Assert.True(secondActionExecuted);
    }

    [Fact]
    public async Task Per_user_mutex_on_windows_times_out_while_another_instance_holds_it_then_releases_access()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var firstMutex = CreateProductionMutex();
        var secondMutex = CreateProductionMutex();
        using var firstActionStarted = new ManualResetEventSlim();
        using var releaseFirstAction = new ManualResetEventSlim();
        var firstExecution = Task.Run(
            () => firstMutex.Execute(
                () =>
                {
                    firstActionStarted.Set();
                    releaseFirstAction.Wait(TestContext.Current.CancellationToken);
                }),
            TestContext.Current.CancellationToken);

        Assert.True(
            firstActionStarted.Wait(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken));

        try
        {
            var secondActionExecuted = false;
            var timedExecution = Task.Run(
                () => Record.Exception(
                    () => secondMutex.Execute(() => secondActionExecuted = true)));

            var completedTask = await Task.WhenAny(
                timedExecution,
                Task.Delay(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
            Assert.Same(timedExecution, completedTask);
            Assert.IsType<TimeoutException>(await timedExecution);
            Assert.False(secondActionExecuted);

            releaseFirstAction.Set();
            await firstExecution;

            secondMutex.Execute(() => secondActionExecuted = true);

            Assert.True(secondActionExecuted);
        }
        finally
        {
            releaseFirstAction.Set();
            await firstExecution;
        }
    }

    [Fact]
    public void Save_on_windows_when_physical_replace_target_is_locked_retains_preference_and_cleans_staging()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var store = CreateStore();
        var existing = Path.Combine(_preferenceDirectory, "existing.db");
        var replacement = Path.Combine(_preferenceDirectory, "replacement.db");
        store.Save(existing);

        using (File.Open(_preferencePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.Throws<IOException>(() => store.Save(replacement));
        }

        Assert.Equal(existing, store.Load());
        Assert.Empty(Directory.GetFiles(_preferenceDirectory, "*.tmp"));
    }

    public void Dispose()
    {
        if (Directory.Exists(_preferenceDirectory))
        {
            Directory.Delete(_preferenceDirectory, recursive: true);
        }
    }

    private DatabaseSelectionPreferenceStore CreateStore(
        IDatabaseSelectionPreferenceStoreFileSystem? files = null,
        IDatabaseSelectionPreferenceStoreExclusiveAccess? access = null) =>
        new(
            new FixedPreferencePath(_preferencePath),
            access ?? new TrackingExclusiveAccess(),
            files ?? new PhysicalPreferenceFileSystem());

    private static IDatabaseSelectionPreferenceStoreExclusiveAccess CreateProductionMutex()
        => new DatabaseSelectionPreferenceStore.PerUserNamedMutex();

    private sealed class FixedPreferencePath(string preferencePath) : IDatabaseSelectionPreferenceStorePath
    {
        public string PreferencePath { get; } = preferencePath;
    }

    private sealed class TrackingExclusiveAccess : IDatabaseSelectionPreferenceStoreExclusiveAccess
    {
        private readonly object _gate = new();
        private int _concurrentExecutions;

        public int MaximumConcurrentExecutions { get; private set; }

        public void Execute(Action action)
        {
            lock (_gate)
            {
                _concurrentExecutions++;
                MaximumConcurrentExecutions = Math.Max(MaximumConcurrentExecutions, _concurrentExecutions);

                try
                {
                    Thread.Sleep(5);
                    action();
                }
                finally
                {
                    _concurrentExecutions--;
                }
            }
        }
    }

    private sealed class TimingOutExclusiveAccess : IDatabaseSelectionPreferenceStoreExclusiveAccess
    {
        public void Execute(Action action) =>
            throw new TimeoutException("Simulated preference access timeout.");
    }

    private sealed class UnreadablePreferenceFileSystem(string preferencePath)
        : IDatabaseSelectionPreferenceStoreFileSystem
    {
        public int DeleteAttempts { get; private set; }

        public string ReadAllText(string path) => throw new UnauthorizedAccessException();

        public void CreateDirectory(string path) => throw new NotSupportedException();

        public void WriteAllText(string path, string contents) => throw new NotSupportedException();

        public void ReplaceAtomically(string temporaryPath, string destinationPath) => throw new NotSupportedException();

        public void DeleteFile(string path)
        {
            Assert.Equal(preferencePath, path);
            DeleteAttempts++;
        }
    }

    private sealed class InMemoryPreferenceFileSystem : IDatabaseSelectionPreferenceStoreFileSystem
    {
        private readonly ConcurrentDictionary<string, string> _files = new(StringComparer.Ordinal);

        public int AtomicReplacementCount { get; private set; }

        public bool FailNextAtomicReplacement { get; set; }

        public List<string> TemporaryPaths { get; } = [];

        public IReadOnlyCollection<string> StoredPaths => _files.Keys.ToArray();

        public IEnumerable<string> StagingPaths => _files.Keys.Where(
            path => path.EndsWith(".tmp", StringComparison.Ordinal));

        public string ReadAllText(string path) => _files[path];

        public void CreateDirectory(string path)
        {
        }

        public void WriteAllText(string path, string contents) => _files[path] = contents;

        public void ReplaceAtomically(string temporaryPath, string destinationPath)
        {
            TemporaryPaths.Add(temporaryPath);
            AtomicReplacementCount++;

            if (FailNextAtomicReplacement)
            {
                FailNextAtomicReplacement = false;
                throw new IOException("Simulated atomic replacement failure.");
            }

            _files[destinationPath] = _files[temporaryPath];
            _files.TryRemove(temporaryPath, out _);
        }

        public void DeleteFile(string path) => _files.TryRemove(path, out _);
    }
}
