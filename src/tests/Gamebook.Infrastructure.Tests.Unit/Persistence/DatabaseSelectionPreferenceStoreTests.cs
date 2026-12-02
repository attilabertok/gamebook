using System.Collections.Concurrent;
using FluentAssertions;
using Gamebook.Infrastructure.Persistence;

namespace Gamebook.Infrastructure.Tests.Persistence;

public sealed class DatabaseSelectionPreferenceStoreTests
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
    public void Should_RejectSave_When_DatabasePathIsRelative()
    {
        var store = CreateStore();

        FluentActions.Invoking(() => store.Save("story.db")).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Should_RejectSaveWithoutWriting_When_DatabasePathIsMalformed()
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
    public void Should_RejectSave_When_AbsoluteDatabasePathIsInvalid(string fileName)
    {
        var store = CreateStore();
        var invalidPath = Path.Combine(preferenceDirectory, fileName);

        FluentActions.Invoking(() => store.Save(invalidPath)).Should().ThrowExactly<ArgumentException>();
    }

    [Fact]
    public void Should_DeleteThePreferenceAndReturnNoSelection_When_PreferenceIsInaccessible()
    {
        var files = new UnreadablePreferenceFileSystem(preferencePath);
        var store = CreateStore(files);

        var selection = store.Load();

        selection.Should().BeNull();
        files.DeleteAttempts.Should().Be(1);
    }

    [Fact]
    public void Should_ReturnNoSelection_When_ExclusiveAccessTimesOut()
    {
        var store = CreateStore(access: new TimingOutExclusiveAccess());

        store.Load().Should().BeNull();
    }

    [Fact]
    public void Should_ReplaceThePreferenceFromATemporaryFileInTheSameDirectory()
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
    public void Should_RetainTheExistingPreferenceAndRemoveStaging_When_AtomicReplacementFails()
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
    public async Task Should_SerializeSaves_When_WritersRunConcurrently()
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
    public void Should_DeriveAStableGlobalPerUserMutexNameWithoutExposingTheSid()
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

    private DatabaseSelectionPreferenceStore CreateStore(
        IDatabaseSelectionPreferenceStoreFileSystem? files = null,
        IDatabaseSelectionPreferenceStoreExclusiveAccess? access = null) =>
        new(
            new FixedPreferencePath(preferencePath),
            access ?? new TrackingExclusiveAccess(),
            files ?? new InMemoryPreferenceFileSystem());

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
