using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Reading;
using Gamebook.Domain.Reading.Effects;
using Gamebook.Domain.Reading.Messages;

namespace Gamebook.Domain.Tests.Reading;

public partial class ReaderReducerTests
{
    private static ReaderState StartWith(Entry entry)
    {
        var started = ReaderReducer.Update(ReaderState.Empty, new StartReading(entry.Id));
        AssertLoadEffect(started.Effect, entry.Id);

        return ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderErrorBase>.Success(entry))).State;
    }

    private static ReaderState FollowTo(ReaderState state, Entry entry)
    {
        var started = ReaderReducer.Update(state, new FollowEntry(entry.Id));
        AssertLoadEffect(started.Effect, entry.Id);

        return ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderErrorBase>.Success(entry))).State;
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

    private static void AssertLoadEffect(Option<ReaderEffectBase> effect, EntryId expectedId)
    {
        var loadEffect = effect.Match(
            some => some.Should().BeOfType<LoadEntry>().Which,
            () => throw new InvalidOperationException("Expected a load effect."));

        loadEffect.Id.Should().Be(expectedId);
    }

    private static void AssertNoEffect(Option<ReaderEffectBase> effect)
    {
        var hasEffect = effect.Match(
            _ => true,
            () => false);

        hasEffect.Should().BeFalse();
    }
}
