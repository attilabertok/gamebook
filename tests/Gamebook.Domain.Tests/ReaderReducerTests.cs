using System.Collections.Immutable;

namespace Gamebook.Domain.Tests;

public sealed class ReaderReducerTests
{
    [Fact]
    public void StartReading_LoadsInitialEntryIntoCurrentFrame()
    {
        var entryA = CreateEntry("A", ["A-1", "A-2"], "B");

        var started = ReaderReducer.Update(ReaderState.Empty, new StartReading(entryA.Id));

        Assert.True(started.State.IsLoading);
        Assert.Empty(started.State.Current.Trail);
        Assert.False(started.State.CanGoBack);
        Assert.False(started.State.CanGoForward);
        AssertLoadEffect(started.Effect, entryA.Id);

        var completed = ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderError>.Success(entryA)));

        Assert.False(completed.State.IsLoading);
        AssertTrail(completed.State.Current, "A");
        Assert.Equal(["A-1", "A-2"], ParagraphTexts(completed.State.Current.Transcript));
        Assert.Equal(["Choose B"], ChoiceTexts(completed.State.Current.CurrentChoices));
        Assert.Empty(StackTrails(completed.State.Back));
        Assert.Empty(StackTrails(completed.State.Forward));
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
        Assert.Equal(["A->B", "A"], StackTrails(state.Back));
        Assert.Empty(StackTrails(state.Forward));
        Assert.Equal(["Choose D"], ChoiceTexts(state.Current.CurrentChoices));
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
        Assert.Equal(["A"], StackTrails(update.State.Back));
        Assert.Equal(["A->B->C"], StackTrails(update.State.Forward));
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
        Assert.Equal(["A->B", "A"], StackTrails(update.State.Back));
        Assert.Empty(StackTrails(update.State.Forward));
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
        Assert.Equal(["A->B", "A"], StackTrails(state.Back));
        Assert.Empty(StackTrails(state.Forward));
    }

    [Fact]
    public void FollowEntry_IgnoresTargetsThatAreNotCurrentChoices()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var invalidTarget = CreateEntryId("C");
        var state = StartWith(entryA);

        var update = ReaderReducer.Update(state, new FollowEntry(invalidTarget));

        Assert.Same(state, update.State);
        Assert.False(update.State.IsLoading);
        AssertTrail(update.State.Current, "A");
        Assert.Equal(["Choose B"], ChoiceTexts(update.State.Current.CurrentChoices));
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

        Assert.Same(state, update.State);
        Assert.False(update.State.IsLoading);
        AssertTrail(update.State.Current, "A", "B");
        Assert.Empty(update.State.Current.CurrentChoices);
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
        Assert.Empty(StackTrails(back.State.Back));
        Assert.Empty(StackTrails(back.State.Forward));
        Assert.Empty(StackTrails(forward.State.Back));
        Assert.Empty(StackTrails(forward.State.Forward));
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

        Assert.True(started.State.IsLoading);
        AssertTrail(started.State.Current, "A", "B", "C");
        Assert.Equal(["A->B", "A"], StackTrails(started.State.Back));
        AssertLoadEffect(started.Effect, entryA.Id);

        var completed = ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderError>.Success(entryA)));

        AssertTrail(completed.State.Current, "A");
        Assert.Empty(StackTrails(completed.State.Back));
        Assert.Empty(StackTrails(completed.State.Forward));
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

        Assert.NotSame(state, roundTripped);
        Assert.Equal(state, roundTripped);
        Assert.Equal(state.GetHashCode(), roundTripped.GetHashCode());
    }

    [Fact]
    public void Transcript_PreservesEntryAndParagraphOrderAcrossTheTrail()
    {
        var entryA = CreateEntry("A", ["A-1", "A-2"], "B");
        var entryB = CreateEntry("B", ["B-1", "B-2"]);

        var state = StartWith(entryA);
        state = FollowTo(state, entryB);

        Assert.Equal(["A-1", "A-2", "B-1", "B-2"], ParagraphTexts(state.Current.Transcript));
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

        Assert.True(started.State.IsLoading);
        AssertTrail(started.State.Current, "A", "B");
        Assert.Equal(["A"], StackTrails(started.State.Back));
        Assert.Equal(["A->B->C"], StackTrails(started.State.Forward));
        AssertLoadEffect(started.Effect, targetD);

        var completed = ReaderReducer.Update(
            started.State,
            new EntryLoaded(Result<Entry, ReaderError>.Failure(new EntryNotFound(targetD))));

        Assert.False(completed.State.IsLoading);
        AssertTrail(completed.State.Current, "A", "B");
        Assert.Equal(["A"], StackTrails(completed.State.Back));
        Assert.Equal(["A->B->C"], StackTrails(completed.State.Forward));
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
            paragraphs.Select(text => new Paragraph(text)).ToImmutableArray(),
            targetCodes
                .Select(targetCode => new Choice($"Choose {targetCode}", CreateEntryId(targetCode)))
                .ToImmutableArray());
    }

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("1"), new ChapterId("1"), new SceneId("1"), new EntryCode(code));

    private static void AssertTrail(ReadingFrame frame, params string[] expectedCodes) =>
        Assert.Equal(expectedCodes, frame.Trail.Select(entry => entry.Id.Code.Value).ToArray());

    private static string[] StackTrails(ImmutableStack<ReadingFrame> stack) =>
        stack.Select(frame => string.Join("->", frame.Trail.Select(entry => entry.Id.Code.Value))).ToArray();

    private static string[] ParagraphTexts(ImmutableArray<Paragraph> paragraphs) =>
        paragraphs.Select(paragraph => paragraph.Text).ToArray();

    private static string[] ChoiceTexts(ImmutableArray<Choice> choices) =>
        choices.Select(choice => choice.Text).ToArray();

    private static void AssertLoadEffect(Option<ReaderEffect> effect, EntryId expectedId)
    {
        var loadEffect = effect.Match(
            some => Assert.IsType<LoadEntry>(some),
            () => throw new InvalidOperationException("Expected a load effect."));

        Assert.Equal(expectedId, loadEffect.Id);
    }

    private static void AssertNoEffect(Option<ReaderEffect> effect)
    {
        var hasEffect = effect.Match(
            _ => true,
            () => false);

        Assert.False(hasEffect);
    }
}
