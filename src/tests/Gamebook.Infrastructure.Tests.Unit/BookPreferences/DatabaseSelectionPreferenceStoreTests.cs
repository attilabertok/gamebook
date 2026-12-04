using System.Collections.Concurrent;
using FluentAssertions;
using Gamebook.Infrastructure.BookPreferences;
using Gamebook.Infrastructure.Testing.Common.Persistence;

namespace Gamebook.Infrastructure.Tests.Unit.BookPreferences;

public partial class DatabaseSelectionPreferenceStoreTests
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
