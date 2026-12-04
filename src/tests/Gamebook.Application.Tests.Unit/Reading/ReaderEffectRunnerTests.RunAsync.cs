using AutoFixture.Xunit3;
using FluentAssertions;
using Gamebook.Application.Reading;
using Gamebook.Application.Testing.Common;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Reading.Effects;
using Gamebook.Domain.Reading.Messages;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Application.Tests.Unit.Reading;

public partial class ReaderEffectRunnerTests
{
    public sealed class RunAsync : ReaderEffectRunnerTests
    {
        [Theory]
        [GamebookAutoData]
        public async Task Should_ReturnTheRequestedEntryAndForwardCancellation_When_LoadingAnEntry(
            [Frozen(Matching.ImplementedInterfaces)] FakeEntrySource source,
            ReaderEffectRunner runner,
            EntryId entryId,
            EntryId targetId)
        {
            var entry = new Entry(entryId, [new Paragraph("A-1")], [new Choice("Choose B", targetId)]);
            source.WithEntry(entry);
            using var cancellation = new CancellationTokenSource();

            var message = await runner.RunAsync(new LoadEntry(entry.Id), cancellation.Token);

            var loaded = message.Should().BeOfType<EntryLoaded>();
            source.LoadedIds.Should().Equal([entry.Id]);
            source.LoadCancellationTokens.Should().Equal([cancellation.Token]);
            AssertLoadedEntry(loaded.Which, entry);
        }

        private static void AssertLoadedEntry(EntryLoaded message, Entry expectedEntry)
        {
            var loaded = message.Result.Match(
                onSuccess: static entry => entry,
                onFailure: error => throw new Xunit.Sdk.XunitException($"Expected success but got {error}."));

            loaded.Should().Be(expectedEntry);
        }
    }
}
