using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using FluentAssertions;
using Gamebook.Infrastructure.Persistence;

namespace Gamebook.Infrastructure.Tests.Persistence;

public sealed class DatabaseSelectionPreferenceStoreTests : IDisposable
{
    private readonly string preferenceDirectory;
    private readonly string preferencePath;

    public DatabaseSelectionPreferenceStoreTests()
    {
        preferenceDirectory = Path.Combine(
            AppContext.BaseDirectory,
            nameof(DatabaseSelectionPreferenceStoreTests),
            Guid.NewGuid().ToString("N"));
        preferencePath = Path.Combine(preferenceDirectory, "database-selection.v1.json");
    }

    [Fact]
    public void Load_when_preference_is_missing_returns_no_selection()
    {
        var store = CreateStore();

        var selection = store.Load();

        selection.Should().BeNull();
    }

    [Fact]
    public void Save_then_load_persists_an_absolute_database_path()
    {
        var expected = Path.Combine(preferenceDirectory, "story.db");
        var store = CreateStore();

        store.Save(expected);

        store.Load().Should().Be(expected);
        using var document = JsonDocument.Parse(File.ReadAllText(preferencePath));
        document.RootElement.GetProperty("version").GetInt32().Should().Be(1);
        document.RootElement.GetProperty("databasePath").GetString().Should().Be(expected);
        document.RootElement.EnumerateObject().Count().Should().Be(2);
    }

    [Fact]
    public void Save_rejects_a_relative_database_path()
    {
        var store = CreateStore();

        FluentActions.Invoking(() => store.Save("story.db")).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Save_rejects_a_malformed_database_path()
    {
        var files = new InMemoryPreferenceFileSystem();
        var store = CreateStore(files);
        var malformedPath = Path.Combine(preferenceDirectory, "story\0.db");

        FluentActions.Invoking(() => store.Save(malformedPath)).Should().ThrowExactly<ArgumentException>();
        files.StoredPaths.Should().BeEmpty();
    }

    [Theory]
    [InlineData("story")]
    [InlineData("story.sqlite")]
    [InlineData("story.dbx")]
    [InlineData("story?.db")]
    public void Save_rejects_an_invalid_absolute_database_path(string fileName)
    {
        var store = CreateStore();
        var invalidPath = Path.Combine(preferenceDirectory, fileName);

        FluentActions.Invoking(() => store.Save(invalidPath)).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Save_accepts_an_absolute_path_with_an_uppercase_db_extension()
    {
        var expected = Path.Combine(preferenceDirectory, "story.DB");
        var store = CreateStore();

        store.Save(expected);

        store.Load().Should().Be(expected);
    }

    [Fact]
    public void Save_replaces_an_existing_physical_preference()
    {
        var store = CreateStore();
        var first = Path.Combine(preferenceDirectory, "first.db");
        var second = Path.Combine(preferenceDirectory, "second.db");

        store.Save(first);
        store.Save(second);

        store.Load().Should().Be(second);
        Directory.GetFiles(preferenceDirectory, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public void Load_when_preference_is_corrupt_deletes_it_and_returns_no_selection()
    {
        Directory.CreateDirectory(preferenceDirectory);
        File.WriteAllText(preferencePath, "{not json");
        var store = CreateStore();

        var selection = store.Load();

        selection.Should().BeNull();
        File.Exists(preferencePath).Should().BeFalse();
    }

    [Theory]
    [InlineData("story")]
    [InlineData("story.sqlite")]
    [InlineData("story.dbx")]
    public void Load_when_preference_contains_an_unsupported_absolute_database_path_deletes_it_and_returns_no_selection(
        string fileName)
    {
        var persistedPath = Path.Combine(preferenceDirectory, fileName);
        Directory.CreateDirectory(preferenceDirectory);
        File.WriteAllText(
            preferencePath,
            JsonSerializer.Serialize(new { version = 1, databasePath = persistedPath }));
        var store = CreateStore();

        var selection = store.Load();

        selection.Should().BeNull();
        File.Exists(preferencePath).Should().BeFalse();
    }

    [Fact]
    public void Load_when_preference_is_inaccessible_deletes_it_and_returns_no_selection()
    {
        var files = new UnreadablePreferenceFileSystem(preferencePath);
        var store = CreateStore(files);

        var selection = store.Load();

        selection.Should().BeNull();
        files.DeleteAttempts.Should().Be(1);
    }

    [Fact]
    public void Load_when_exclusive_access_times_out_returns_no_selection()
    {
        var store = CreateStore(access: new TimingOutExclusiveAccess());

        store.Load().Should().BeNull();
    }

    [Fact]
    public void Save_replaces_the_preference_from_a_same_directory_temporary_file()
    {
        var files = new InMemoryPreferenceFileSystem();
        var store = CreateStore(files);
        var first = Path.Combine(preferenceDirectory, "first.db");
        var second = Path.Combine(preferenceDirectory, "second.db");

        store.Save(first);
        store.Save(second);

        files.AtomicReplacementCount.Should().Be(2);
        files.TemporaryPaths.Should().AllSatisfy(temporaryPath => Path.GetDirectoryName(temporaryPath).Should().Be(preferenceDirectory));
        store.Load().Should().Be(second);
    }

    [Fact]
    public void Save_when_atomic_replacement_fails_retains_existing_preference_and_removes_staging()
    {
        var files = new InMemoryPreferenceFileSystem();
        var store = CreateStore(files);
        var existing = Path.Combine(preferenceDirectory, "existing.db");
        var replacement = Path.Combine(preferenceDirectory, "replacement.db");
        store.Save(existing);
        files.FailNextAtomicReplacement = true;

        FluentActions.Invoking(() => store.Save(replacement)).Should().ThrowExactly<IOException>();

        store.Load().Should().Be(existing);
        files.StagingPaths.Should().BeEmpty();
    }

    [Fact]
    public async Task Concurrent_writers_are_serialized()
    {
        var files = new InMemoryPreferenceFileSystem();
        var access = new TrackingExclusiveAccess();
        var store = CreateStore(files, access);
        var paths = Enumerable.Range(0, 8)
            .Select(index => Path.Combine(preferenceDirectory, $"story-{index}.db"))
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

        access.MaximumConcurrentExecutions.Should().Be(1);
        paths.Should().Contain(store.Load());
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

        firstUserName.Should().StartWith(@"Global\Gamebook.DatabaseSelectionPreferenceStore.v1.");
        sameUserName.Should().Be(firstUserName);
        otherUserName.Should().NotBe(firstUserName);
        firstUserName.Should().NotContain("S-1-5-21-100-200-300-400");
    }

    [Fact]
    public void Per_user_mutex_releases_exclusive_access_when_the_action_fails()
    {
        var exclusiveAccess = CreateProductionMutex();

        FluentActions.Invoking(() => exclusiveAccess.Execute(() => throw new InvalidOperationException("expected"))).Should().ThrowExactly<InvalidOperationException>();

        var executed = false;
        exclusiveAccess.Execute(() => executed = true);

        executed.Should().BeTrue();
    }

    [Fact]
    public void Per_user_mutex_grants_its_owner_access_to_an_existing_mutex()
    {
        var firstMutex = CreateProductionMutex();
        var secondMutex = CreateProductionMutex();
        var secondActionExecuted = false;

        firstMutex.Execute(
            () => secondMutex.Execute(() => secondActionExecuted = true));

        secondActionExecuted.Should().BeTrue();
    }

    [Fact]
    public async Task Should_TimeOutThenReacquireAccess_When_AnotherInstanceHoldsTheWindowsMutex()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var firstMutex = CreateProductionMutex();
        var secondMutex = CreateProductionMutex();
        var cancellationToken = TestContext.Current.CancellationToken;
        var upperBound = TimeSpan.FromSeconds(2);
        var firstActionStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var contentionStarted = new ManualResetEventSlim();
        using var releaseFirstAction = new ManualResetEventSlim();
        var firstExecution = Task.Factory.StartNew(
            () => firstMutex.Execute(
                () =>
                {
                    firstActionStarted.SetResult();
                    contentionStarted.Wait(cancellationToken);
                    releaseFirstAction.Wait(upperBound, cancellationToken);
                }),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        try
        {
            // Propagate an owner startup failure as well as a successful acquisition.
            await Task.WhenAny(firstActionStarted.Task, firstExecution).Unwrap().WaitAsync(cancellationToken);

            var secondActionExecuted = false;
            var elapsed = Stopwatch.StartNew();
            contentionStarted.Set();
            var failure = Record.Exception(() => secondMutex.Execute(() => secondActionExecuted = true));
            elapsed.Stop();

            releaseFirstAction.Set();
            failure.Should().BeOfType<TimeoutException>();
            elapsed.Elapsed.Should().BeLessThan(upperBound);
            secondActionExecuted.Should().BeFalse();

            await firstExecution;
            secondMutex.Execute(() => secondActionExecuted = true);

            secondActionExecuted.Should().BeTrue();
        }
        finally
        {
            contentionStarted.Set();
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
        var existing = Path.Combine(preferenceDirectory, "existing.db");
        var replacement = Path.Combine(preferenceDirectory, "replacement.db");
        store.Save(existing);

        using (File.Open(preferencePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            FluentActions.Invoking(() => store.Save(replacement)).Should().ThrowExactly<IOException>();
        }

        store.Load().Should().Be(existing);
        Directory.GetFiles(preferenceDirectory, "*.tmp").Should().BeEmpty();
    }

    public void Dispose()
    {
        if (Directory.Exists(preferenceDirectory))
        {
            Directory.Delete(preferenceDirectory, recursive: true);
        }
    }

    private IDatabaseSelectionPreferenceStoreExclusiveAccess CreateProductionMutex()
        => new DatabaseSelectionPreferenceStore.PerUserNamedMutex(Path.GetFileName(preferenceDirectory));

    private DatabaseSelectionPreferenceStore CreateStore(
        IDatabaseSelectionPreferenceStoreFileSystem? files = null,
        IDatabaseSelectionPreferenceStoreExclusiveAccess? access = null) =>
        new(
            new FixedPreferencePath(preferencePath),
            access ?? new TrackingExclusiveAccess(),
            files ?? new PhysicalPreferenceFileSystem());

    private sealed class FixedPreferencePath(string preferencePath) : IDatabaseSelectionPreferenceStorePath
    {
        public string PreferencePath { get; } = preferencePath;
    }

    private sealed class TrackingExclusiveAccess : IDatabaseSelectionPreferenceStoreExclusiveAccess
    {
        private readonly object gate = new();
        private int concurrentExecutions;

        public int MaximumConcurrentExecutions { get; private set; }

        public void Execute(Action action)
        {
            lock (gate)
            {
                concurrentExecutions++;
                MaximumConcurrentExecutions = Math.Max(MaximumConcurrentExecutions, concurrentExecutions);

                try
                {
                    Thread.Sleep(5);
                    action();
                }
                finally
                {
                    concurrentExecutions--;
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
            path.Should().Be(preferencePath);
            DeleteAttempts++;
        }
    }

    private sealed class InMemoryPreferenceFileSystem : IDatabaseSelectionPreferenceStoreFileSystem
    {
        private readonly ConcurrentDictionary<string, string> files = new(StringComparer.Ordinal);

        public int AtomicReplacementCount { get; private set; }

        public bool FailNextAtomicReplacement { get; set; }

        public List<string> TemporaryPaths { get; } = [];

        public IReadOnlyCollection<string> StoredPaths => [.. files.Keys];

        public IEnumerable<string> StagingPaths => files.Keys.Where(
            path => path.EndsWith(".tmp", StringComparison.Ordinal));

        public string ReadAllText(string path) => files[path];

        public void CreateDirectory(string path)
        {
        }

        public void WriteAllText(string path, string contents) => files[path] = contents;

        public void ReplaceAtomically(string temporaryPath, string destinationPath)
        {
            TemporaryPaths.Add(temporaryPath);
            AtomicReplacementCount++;

            if (FailNextAtomicReplacement)
            {
                FailNextAtomicReplacement = false;
                throw new IOException("Simulated atomic replacement failure.");
            }

            files[destinationPath] = files[temporaryPath];
            files.TryRemove(temporaryPath, out _);
        }

        public void DeleteFile(string path) => files.TryRemove(path, out _);
    }
}
