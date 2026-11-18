using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Domain.Effects;
using Gamebook.Domain.Ids;
using Gamebook.Domain.Messages;

namespace Gamebook.Application.Tests;

public sealed class ReaderControllerTestsEffectRunner
{
    [Fact]
    public async Task RunAsync_LoadEntry_UsesSourceAndReturnsEntryLoaded()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var source = new FakeEntrySource().WithEntry(entryA);
        var runner = new ReaderEffectRunner(source);
        using var cancellation = new CancellationTokenSource();

        var message = await runner.RunAsync(new LoadEntry(entryA.Id), cancellation.Token);

        var loaded = message.Should().BeOfType<EntryLoaded>();
        source.LoadedIds.Should().Equal([entryA.Id]);
        source.LoadCancellationTokens.Should().Equal([cancellation.Token]);
        AssertLoadedEntry(loaded.Which, entryA);
    }

    private static void AssertLoadedEntry(EntryLoaded message, Entry expectedEntry)
    {
        var loaded = message.Result.Match(
            onSuccess: static entry => entry,
            onFailure: error => throw new Xunit.Sdk.XunitException($"Expected success but got {error}."));

        loaded.Should().Be(expectedEntry);
    }

    private static Entry CreateEntry(string code, string[] paragraphs, params string[] targetCodes)
    {
        var id = CreateEntryId(code);

        return new Entry(
            id,
            [.. paragraphs.Select(text => new Paragraph(text))],
            [
                .. targetCodes
                    .Select(targetCode => new Choice($"Choose {targetCode}", CreateEntryId(targetCode)))
            ]);
    }

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("1"), new ChapterId("1"), new SceneId("1"), new EntryCode(code));
}
