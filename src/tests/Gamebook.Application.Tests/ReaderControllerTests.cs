using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using Gamebook.Domain;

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

        var loaded = Assert.IsType<EntryLoaded>(message);
        Assert.Equal([entryA.Id], source.LoadedIds);
        Assert.Equal([cancellation.Token], source.LoadCancellationTokens);
        AssertLoadedEntry(loaded, entryA);
    }

    private static void AssertLoadedEntry(EntryLoaded message, Entry expectedEntry)
    {
        var loaded = message.Result.Match(
            onSuccess: static entry => entry,
            onFailure: error => throw new Xunit.Sdk.XunitException($"Expected success but got {error}."));

        Assert.Equal(expectedEntry, loaded);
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
}

public sealed class ReaderControllerTests
{
    [Fact]
    public async Task DispatchAsync_StartReading_LoadsSelectedEntryAndUpdatesState()
    {
        var entryA = CreateEntry("A", ["A-1", "A-2"], "B");
        var source = new FakeEntrySource().WithEntry(entryA);
        var controller = new ReaderController(source);

        var state = await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

        Assert.Same(controller.State, state);
        Assert.False(state.IsLoading);
        AssertTrail(state.Current, "A");
        Assert.Equal(["A-1", "A-2"], ParagraphTexts(state.Current.Transcript));
        Assert.Equal(["Choose B"], ChoiceTexts(state.Current.CurrentChoices));
        Assert.Empty(StackTrails(state.Back));
        Assert.Empty(StackTrails(state.Forward));
        Assert.Equal([entryA.Id], source.LoadedIds);
    }

    [Fact]
    public async Task DispatchAsync_FollowBackForwardAndRestart_UsesReducerNavigationAndEffects()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C");
        var entryC = CreateEntry("C", ["C-1"]);
        var source = new FakeEntrySource()
            .WithEntry(entryA)
            .WithEntry(entryB)
            .WithEntry(entryC);
        var controller = new ReaderController(source);

        await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);
        await controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken);
        await controller.DispatchAsync(new FollowEntry(entryC.Id), TestContext.Current.CancellationToken);

        AssertTrail(controller.State.Current, "A", "B", "C");
        Assert.Equal([entryA.Id, entryB.Id, entryC.Id], source.LoadedIds);

        await controller.DispatchAsync(new GoBack(), TestContext.Current.CancellationToken);

        AssertTrail(controller.State.Current, "A", "B");
        Assert.Equal(["A"], StackTrails(controller.State.Back));
        Assert.Equal(["A->B->C"], StackTrails(controller.State.Forward));
        Assert.Equal([entryA.Id, entryB.Id, entryC.Id], source.LoadedIds);

        await controller.DispatchAsync(new GoForward(), TestContext.Current.CancellationToken);

        AssertTrail(controller.State.Current, "A", "B", "C");
        Assert.Equal(["A->B", "A"], StackTrails(controller.State.Back));
        Assert.Empty(StackTrails(controller.State.Forward));
        Assert.Equal([entryA.Id, entryB.Id, entryC.Id], source.LoadedIds);

        await controller.DispatchAsync(new Restart(), TestContext.Current.CancellationToken);

        AssertTrail(controller.State.Current, "A");
        Assert.Empty(StackTrails(controller.State.Back));
        Assert.Empty(StackTrails(controller.State.Forward));
        Assert.Equal([entryA.Id, entryB.Id, entryC.Id, entryA.Id], source.LoadedIds);
    }

    [Fact]
    public async Task DispatchAsync_FailedFollowLoad_PreservesCurrentStateAndHistory()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C", "D");
        var entryC = CreateEntry("C", ["C-1"]);
        var targetD = CreateEntryId("D");
        var source = new FakeEntrySource()
            .WithEntry(entryA)
            .WithEntry(entryB)
            .WithEntry(entryC)
            .WithFailure(targetD, new EntryNotFound(targetD));
        var controller = new ReaderController(source);

        await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);
        await controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken);
        await controller.DispatchAsync(new FollowEntry(entryC.Id), TestContext.Current.CancellationToken);
        await controller.DispatchAsync(new GoBack(), TestContext.Current.CancellationToken);

        var beforeFailure = controller.State;

        await controller.DispatchAsync(new FollowEntry(targetD), TestContext.Current.CancellationToken);

        Assert.Equal(beforeFailure, controller.State);
        Assert.False(controller.State.IsLoading);
        AssertTrail(controller.State.Current, "A", "B");
        Assert.Equal(["A"], StackTrails(controller.State.Back));
        Assert.Equal(["A->B->C"], StackTrails(controller.State.Forward));
        Assert.Equal([entryA.Id, entryB.Id, entryC.Id, targetD], source.LoadedIds);
    }

    [Fact]
    public async Task DispatchAsync_AlreadyCancelledLoad_RestoresPriorStateWithoutStartingAnotherLoad()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"]);
        var source = new FakeEntrySource()
            .WithEntry(entryA)
            .WithCancellableEntry(entryB);
        var controller = new ReaderController(source);

        await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

        var priorState = controller.State;
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAsync<OperationCanceledException>(
            () => controller.DispatchAsync(new FollowEntry(entryB.Id), cancellation.Token));

        Assert.Equal(priorState, controller.State);
        Assert.False(controller.State.IsLoading);
        Assert.Equal([entryA.Id], source.LoadedIds);
        Assert.Equal([TestContext.Current.CancellationToken], source.LoadCancellationTokens);
    }

    [Fact]
    public async Task DispatchAsync_UnexpectedLoadException_RestoresPriorStateAndRethrows()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"]);
        var exception = new InvalidOperationException("boom");
        var source = new FakeEntrySource()
            .WithEntry(entryA)
            .WithEntry(entryB)
            .WithThrownException(entryB.Id, exception);
        var controller = new ReaderController(source);

        await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

        var priorState = controller.State;
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(
            () => controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken));

        Assert.Same(exception, thrown);
        Assert.Equal(priorState, controller.State);
        Assert.False(controller.State.IsLoading);
        Assert.Equal([entryA.Id, entryB.Id], source.LoadedIds);
    }

    [Fact]
    public async Task DispatchAsync_CancellationRequestedAfterLoadSucceeds_RestoresPriorStateAndRethrows()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"]);
        using var cancellation = new CancellationTokenSource();
        var source = new FakeEntrySource()
            .WithEntry(entryA)
            .WithEntry(entryB)
            .WithCancellationRequestedAfterSuccessfulLoad(entryB.Id, cancellation);
        var controller = new ReaderController(source);

        await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

        var priorState = controller.State;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => controller.DispatchAsync(new FollowEntry(entryB.Id), cancellation.Token));

        Assert.Equal(priorState, controller.State);
        Assert.False(controller.State.IsLoading);
        Assert.Equal([entryA.Id, entryB.Id], source.LoadedIds);
        Assert.Equal([TestContext.Current.CancellationToken, cancellation.Token], source.LoadCancellationTokens);
    }

    [Fact]
    public async Task DispatchAsync_ConcurrentDispatches_AreSerializedWithoutCorruptingStateOrHistory()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C");
        var entryC = CreateEntry("C", ["C-1"]);
        var source = new FakeEntrySource()
            .WithEntry(entryA)
            .WithDelayedEntry(entryB)
            .WithEntry(entryC);
        var controller = new ReaderController(source);

        await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

        var followBTask = controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken);
        await source.WaitForDelayedLoadToStartAsync(entryB.Id, TestContext.Current.CancellationToken);

        var followCTask = controller.DispatchAsync(new FollowEntry(entryC.Id), TestContext.Current.CancellationToken);

        source.ReleaseDelayedEntry(entryB.Id);

        await Task.WhenAll(followBTask, followCTask);

        Assert.False(controller.State.IsLoading);
        AssertTrail(controller.State.Current, "A", "B", "C");
        Assert.Equal(["A->B", "A"], StackTrails(controller.State.Back));
        Assert.Empty(StackTrails(controller.State.Forward));
        Assert.Equal([entryA.Id, entryB.Id, entryC.Id], source.LoadedIds);
    }

    [Fact]
    public async Task DispatchAsync_CancelledWhileQueued_DoesNotMutateStateOrStartAnotherLoad()
    {
        var entryA = CreateEntry("A", ["A-1"], "B");
        var entryB = CreateEntry("B", ["B-1"], "C");
        var entryC = CreateEntry("C", ["C-1"]);
        var source = new FakeEntrySource()
            .WithEntry(entryA)
            .WithDelayedEntry(entryB)
            .WithEntry(entryC);
        var controller = new ReaderController(source);

        await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

        var followBTask = controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken);
        await source.WaitForDelayedLoadToStartAsync(entryB.Id, TestContext.Current.CancellationToken);

        using var cancellation = new CancellationTokenSource();
        var queuedFollowTask = controller.DispatchAsync(new FollowEntry(entryC.Id), cancellation.Token);
        await cancellation.CancelAsync();

        source.ReleaseDelayedEntry(entryB.Id);

        await followBTask;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queuedFollowTask);

        Assert.False(controller.State.IsLoading);
        AssertTrail(controller.State.Current, "A", "B");
        Assert.Equal(["A"], StackTrails(controller.State.Back));
        Assert.Empty(StackTrails(controller.State.Forward));
        Assert.Equal([entryA.Id, entryB.Id], source.LoadedIds);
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
}

file sealed class FakeEntrySource : IEntrySource
{
    private readonly Dictionary<EntryId, Result<Entry, ReaderError>> _entries = [];
    private readonly HashSet<EntryId> _cancellableEntries = [];
    private readonly Dictionary<EntryId, Exception> _thrownExceptions = [];
    private readonly Dictionary<EntryId, DelayedLoad> _delayedLoads = [];
    private readonly Dictionary<EntryId, Action> _afterSuccessfulLoads = [];

    public List<EntryId> LoadedIds { get; } = [];

    public List<CancellationToken> LoadCancellationTokens { get; } = [];

    public FakeEntrySource WithEntry(Entry entry)
    {
        _entries[entry.Id] = Result<Entry, ReaderError>.Success(entry);
        return this;
    }

    public FakeEntrySource WithFailure(EntryId id, ReaderError error)
    {
        _entries[id] = Result<Entry, ReaderError>.Failure(error);
        return this;
    }

    public FakeEntrySource WithCancellableEntry(Entry entry)
    {
        _entries[entry.Id] = Result<Entry, ReaderError>.Success(entry);
        _cancellableEntries.Add(entry.Id);
        return this;
    }

    public FakeEntrySource WithThrownException(EntryId id, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        _thrownExceptions[id] = exception;
        return this;
    }

    public FakeEntrySource WithDelayedEntry(Entry entry)
    {
        _entries[entry.Id] = Result<Entry, ReaderError>.Success(entry);
        _delayedLoads[entry.Id] = new DelayedLoad();
        return this;
    }

    public FakeEntrySource WithCancellationRequestedAfterSuccessfulLoad(
        EntryId id,
        CancellationTokenSource cancellation)
    {
        ArgumentNullException.ThrowIfNull(cancellation);
        _afterSuccessfulLoads[id] = cancellation.Cancel;
        return this;
    }

    public Task WaitForDelayedLoadToStartAsync(EntryId id, CancellationToken ct) =>
        _delayedLoads[id].Started.Task.WaitAsync(ct);

    public void ReleaseDelayedEntry(EntryId id) =>
        _delayedLoads[id].Release.TrySetResult();

    public async Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken ct)
    {
        LoadedIds.Add(id);
        LoadCancellationTokens.Add(ct);

        if (_thrownExceptions.TryGetValue(id, out var exception))
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }

        if (_delayedLoads.TryGetValue(id, out var delayedLoad))
        {
            delayedLoad.Started.TrySetResult();
            await delayedLoad.Release.Task.WaitAsync(ct);
        }

        if (_cancellableEntries.Contains(id))
        {
            ct.ThrowIfCancellationRequested();
        }

        var loadResult =
            _entries.TryGetValue(id, out var result)
                ? result
                : Result<Entry, ReaderError>.Failure(new EntryNotFound(id));

        loadResult.Match(
            _ =>
            {
                if (_afterSuccessfulLoads.TryGetValue(id, out var onSuccess))
                {
                    onSuccess();
                }

                return 0;
            },
            _ => 0);

        return loadResult;
    }

    public Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, ReaderError>.Success(ImmutableArray<EntryId>.Empty));

    private sealed class DelayedLoad
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
