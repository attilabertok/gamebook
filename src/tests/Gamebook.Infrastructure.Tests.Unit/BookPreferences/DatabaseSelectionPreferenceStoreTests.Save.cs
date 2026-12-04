using FluentAssertions;
using Gamebook.Infrastructure.Testing.Common.Persistence;

namespace Gamebook.Infrastructure.Tests.Unit.BookPreferences;

public partial class DatabaseSelectionPreferenceStoreTests
{
    public sealed class Save : DatabaseSelectionPreferenceStoreTests
    {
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
    }
}
