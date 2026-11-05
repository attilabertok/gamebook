using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Domain.Effects;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Domain.Messages;

namespace Gamebook.Domain.Tests;

public sealed class ReaderReducerTests
{
    [Fact]
    public void StartReading_LoadsInitialEntryIntoCurrentFrame()
    {
        var entryA = CreateEntry("A", ["A-1", "A-2"], "B");

        var started = ReaderReducer.Update(ReaderState.Empty, new StartReading(entryA.Id));

        started.State.IsLoading.Should().BeTrue();
        started.State.Current.Trail.Should().BeEmpty();
        started.State.CanGoBack.Should().BeFalse();
        started.State.CanGoForward.Should().BeFalse();
        AssertLoadEffect(started.Effect, entryA.Id);

        var completed = ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderError>.Success(entryA)));

        completed.State.IsLoading.Should().BeFalse();
        AssertTrail(completed.State.Current, "A");
        ParagraphTexts(completed.State.Current.Transcript).Should().Equal(["A-1", "A-2"]);
        ChoiceTexts(completed.State.Current.CurrentChoices).Should().Equal(["Choose B"]);
        StackTrails(completed.State.Back).Should().BeEmpty();
        StackTrails(completed.State.Forward).Should().BeEmpty();
        AssertNoEffect(completed.Effect);
    }

    [Fact]
    public void FollowingEntries_BuildsTrailAndBackHistoryForAtoBtoC()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C");
        var entryC = CreateEntry("C", ["C-1"], "D");

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);
        state = FollowTo(state, entryC);

        AssertTrail(state.Current, "A", "B", "C");
        StackTrails(state.Back).Should().Equal(["A->B", "A"]);
        StackTrails(state.Forward).Should().BeEmpty();
        ChoiceTexts(state.Current.CurrentChoices).Should().Equal(["Choose D"]);
    }

    [Fact]
    public void GoBack_RestoresPreviousFrameAndMovesCurrentToForward()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C");
        var entryC = CreateEntry("C", ["C-1"], "D");

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);
        state = FollowTo(state, entryC);

        var update = ReaderReducer.Update(state, new GoBack());

        AssertTrail(update.State.Current, "A", "B");
        StackTrails(update.State.Back).Should().Equal(["A"]);
        StackTrails(update.State.Forward).Should().Equal(["A->B->C"]);
        AssertNoEffect(update.Effect);
    }

    [Fact]
    public void GoForward_RestoresNextFrameWhenAvailable()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C");
        var entryC = CreateEntry("C", ["C-1"], "D");

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);
        state = FollowTo(state, entryC);
        state = ReaderReducer.Update(state, new GoBack()).State;

        var update = ReaderReducer.Update(state, new GoForward());

        AssertTrail(update.State.Current, "A", "B", "C");
        StackTrails(update.State.Back).Should().Equal(["A->B", "A"]);
        StackTrails(update.State.Forward).Should().BeEmpty();
        AssertNoEffect(update.Effect);
    }

    [Fact]
    public void FollowingAfterBack_ClearsForwardWhenBranchingToD()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C", "D");
        var entryC = CreateEntry("C", ["C-1"]);
        var entryD = CreateEntry("D", ["D-1"]);

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);
        state = FollowTo(state, entryC);
        state = ReaderReducer.Update(state, new GoBack()).State;
        state = FollowTo(state, entryD);

        AssertTrail(state.Current, "A", "B", "D");
        StackTrails(state.Back).Should().Equal(["A->B", "A"]);
        StackTrails(state.Forward).Should().BeEmpty();
    }

    [Fact]
    public void FollowEntry_IgnoresTargetsThatAreNotCurrentChoices()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var invalidTarget = CreateEntryId("C");
        var state = StartWith(entryA);

        var update = ReaderReducer.Update(state, new FollowEntry(invalidTarget));

        update.State.Should().BeSameAs(state);
        update.State.IsLoading.Should().BeFalse();
        AssertTrail(update.State.Current, "A");
        ChoiceTexts(update.State.Current.CurrentChoices).Should().Equal(["Choose B"]);
        AssertNoEffect(update.Effect);
    }

    [Fact]
    public void FollowEntry_IgnoresTargetsWhenCurrentEntryIsAnEnding()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"]);
        var invalidTarget = CreateEntryId("C");
        var state = StartWith(entryA);
        state = FollowTo(state, entryB);

        var update = ReaderReducer.Update(state, new FollowEntry(invalidTarget));

        update.State.Should().BeSameAs(state);
        update.State.IsLoading.Should().BeFalse();
        AssertTrail(update.State.Current, "A", "B");
        update.State.Current.CurrentChoices.Should().BeEmpty();
        AssertNoEffect(update.Effect);
    }

    [Fact]
    public void GoBackAndGoForward_AreSafeWhenHistoryStacksAreEmpty()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var state = StartWith(entryA);

        var back = ReaderReducer.Update(state, new GoBack());
        var forward = ReaderReducer.Update(back.State, new GoForward());

        AssertTrail(back.State.Current, "A");
        AssertTrail(forward.State.Current, "A");
        StackTrails(back.State.Back).Should().BeEmpty();
        StackTrails(back.State.Forward).Should().BeEmpty();
        StackTrails(forward.State.Back).Should().BeEmpty();
        StackTrails(forward.State.Forward).Should().BeEmpty();
        AssertNoEffect(back.Effect);
        AssertNoEffect(forward.Effect);
    }

    [Fact]
    public void Restart_ReloadsStartingEntryAndClearsHistory()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C");
        var entryC = CreateEntry("C", ["C-1"]);

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);
        state = FollowTo(state, entryC);

        var started = ReaderReducer.Update(state, new Restart());

        started.State.IsLoading.Should().BeTrue();
        AssertTrail(started.State.Current, "A", "B", "C");
        StackTrails(started.State.Back).Should().Equal(["A->B", "A"]);
        AssertLoadEffect(started.Effect, entryA.Id);

        var completed = ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderError>.Success(entryA)));

        AssertTrail(completed.State.Current, "A");
        StackTrails(completed.State.Back).Should().BeEmpty();
        StackTrails(completed.State.Forward).Should().BeEmpty();
        AssertNoEffect(completed.Effect);
    }

    [Fact]
    public void ReaderStateEquality_IsStructuralAcrossBackForwardRoundTrip()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C");
        var entryC = CreateEntry("C", ["C-1"]);

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);
        state = FollowTo(state, entryC);

        var roundTripped = ReaderReducer.Update(
            ReaderReducer.Update(state, new GoBack()).State,
            new GoForward()).State;

        roundTripped.Should().NotBeSameAs(state);
        roundTripped.Should().Be(state);
        roundTripped.GetHashCode().Should().Be(state.GetHashCode());
    }

    [Fact]
    public void Transcript_PreservesEntryAndParagraphOrderAcrossTheTrail()
    {
        var entryA = CreateEntry("A", ["A-1", "A-2"], "B");
        var entryB = CreateEntry("B", ["B-1", "B-2"]);

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);

        ParagraphTexts(state.Current.Transcript).Should().Equal(["A-1", "A-2", "B-1", "B-2"]);
    }

    [Fact]
    public void Story_InterleavesSelectedChoicesAndFollowsBackAndForward()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"]);

        var state = FollowTo(StartWith(entryA), entryB);

        var blank = Paragraph.Empty.Text;
        var full = new[] { "A-1", blank, "Choose B", "B-1", blank };

        state.Current.Story.Select(item => item.Text).Should().Equal(full);
        state.Current.Story[2].IsChoice.Should().BeTrue();

        var back = ReaderReducer.Update(state, new GoBack()).State;
        back.Current.Story.Select(item => item.Text).Should().Equal(["A-1", blank]);

        var forward = ReaderReducer.Update(back, new GoForward()).State;
        forward.Current.Story.Select(item => item.Text).Should().Equal(full);
    }

    [Fact]
    public void Story_ExposesSpeakerLinesOnItems()
    {
        var entryA = CreateEntry("A", ["[Ann]: Hi\nNarration"], "B");
        var entryB = CreateEntry("B", ["B-1"]);

        var story = FollowTo(StartWith(entryA), entryB).Current.Story;

        story[0].Text.Should().Be("[Ann]: Hi\nNarration");
        story[0].Lines.Should().Equal(new StoryLine("Ann", "Hi"), new StoryLine(null, "Narration"));
        story[1].Lines.Should().Equal(new StoryLine(null, Paragraph.Empty.Text));
        story[2].IsChoice.Should().BeTrue();
        story[2].Lines.Should().Equal(new StoryLine(null, "Choose B"));
    }

    [Fact]
    public void EntryNotFound_OnFollow_PreservesCurrentStateAndHistory()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C", "D");
        var entryC = CreateEntry("C", ["C-1"]);
        var targetD = CreateEntryId("D");

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);
        state = FollowTo(state, entryC);
        state = ReaderReducer.Update(state, new GoBack()).State;

        var started = ReaderReducer.Update(state, new FollowEntry(targetD));

        started.State.IsLoading.Should().BeTrue();
        AssertTrail(started.State.Current, "A", "B");
        StackTrails(started.State.Back).Should().Equal(["A"]);
        StackTrails(started.State.Forward).Should().Equal(["A->B->C"]);
        AssertLoadEffect(started.Effect, targetD);

        var completed = ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderError>.Failure(new EntryNotFound(targetD))));

        completed.State.IsLoading.Should().BeFalse();
        AssertTrail(completed.State.Current, "A", "B");
        StackTrails(completed.State.Back).Should().Equal(["A"]);
        StackTrails(completed.State.Forward).Should().Equal(["A->B->C"]);
        AssertNoEffect(completed.Effect);
    }

    private static ReaderState StartWith(Entry entry)
    {
        var started = ReaderReducer.Update(ReaderState.Empty, new StartReading(entry.Id));
        AssertLoadEffect(started.Effect, entry.Id);

        return ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderError>.Success(entry))).State;
    }

    private static ReaderState FollowTo(ReaderState state, Entry entry)
    {
        var started = ReaderReducer.Update(state, new FollowEntry(entry.Id));
        AssertLoadEffect(started.Effect, entry.Id);

        return ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderError>.Success(entry))).State;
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

    private static void AssertTrail(ReadingFrame frame, params string[] expectedCodes) =>
        frame.Trail.Select(entry => entry.Id.Code.Value).ToArray().Should().Equal(expectedCodes);

    private static string[] StackTrails(ImmutableStack<ReadingFrame> stack) =>
        [.. stack.Select(frame => string.Join("->", frame.Trail.Select(entry => entry.Id.Code.Value)))];

    private static string[] ParagraphTexts(ImmutableArray<Paragraph> paragraphs) =>
        [.. paragraphs.Select(paragraph => paragraph.Text)];

    private static string[] ChoiceTexts(ImmutableArray<Choice> choices) =>
        [.. choices.Select(choice => choice.Text)];

    private static void AssertLoadEffect(Option<ReaderEffect> effect, EntryId expectedId)
    {
        var loadEffect = effect.Match(
            some => some.Should().BeOfType<LoadEntry>().Which,
            () => throw new InvalidOperationException("Expected a load effect."));

        loadEffect.Id.Should().Be(expectedId);
    }

    private static void AssertNoEffect(Option<ReaderEffect> effect)
    {
        var hasEffect = effect.Match(
            _ => true,
            () => false);

        hasEffect.Should().BeFalse();
    }
}
