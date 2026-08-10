using System.Collections.Immutable;
using Gamebook.Application;
using Gamebook.Desktop;
using Gamebook.Desktop.ViewModels;
using Gamebook.Domain;

namespace Gamebook.Desktop.Tests;

public sealed class ReaderViewModelBehaviorTests
{
    [Fact]
    public async Task UiOperationGuard_reports_exceptions_without_rethrowing()
    {
        var errors = new List<string>();
        var guard = new UiOperationGuard(new FakeErrorDialogService(errors));

        var completed = await guard.RunAsync(
            ct => throw new InvalidOperationException("database locked"),
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(completed);
        Assert.Equal(["database locked"], errors);
    }

    [Fact]
    public async Task UiOperationGuard_runs_failure_callback_after_reporting_error()
    {
        var errors = new List<string>();
        var failures = new List<string>();
        var guard = new UiOperationGuard(new FakeErrorDialogService(errors));

        var completed = await guard.RunAsync(
            ct => throw new InvalidOperationException("startup failed"),
            onFailure: ct =>
            {
                failures.Add("closed");
                return Task.CompletedTask;
            },
            cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(completed);
        Assert.Equal(["startup failed"], errors);
        Assert.Equal(["closed"], failures);
    }

    [Fact]
    public async Task UiOperationGuard_waits_for_error_completion_before_running_failure_callback()
    {
        var events = new List<string>();
        var errorDialog = new BlockingErrorDialogService(events);
        var guard = new UiOperationGuard(errorDialog);

        var completion = guard.RunAsync(
            ct => throw new InvalidOperationException("reader crashed"),
            onFailure: ct =>
            {
                events.Add("failure");
                return Task.CompletedTask;
            },
            cancellationToken: TestContext.Current.CancellationToken);

        await errorDialog.WaitUntilShownAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["error:reader crashed"], events);

        errorDialog.Release();
        await completion;

        Assert.Equal(["error:reader crashed", "error-dismissed", "failure"], events);
    }

    [Fact]
    public async Task UiOperationGuard_treats_shutdown_cancellation_during_error_reporting_as_a_harmless_exit()
    {
        var events = new List<string>();
        var errorDialog = new BlockingErrorDialogService(events);
        var guard = new UiOperationGuard(errorDialog);
        using var shutdown = new CancellationTokenSource();

        var completion = guard.RunAsync(
            ct => throw new InvalidOperationException("reader crashed"),
            onFailure: ct =>
            {
                events.Add("failure");
                return Task.CompletedTask;
            },
            cancellationToken: shutdown.Token);

        await errorDialog.WaitUntilShownAsync(TestContext.Current.CancellationToken);
        shutdown.Cancel();
        var completed = await completion;

        Assert.False(completed);
        Assert.Equal(["error:reader crashed"], events);
    }

    [Fact]
    public async Task RestartFromHomeAsync_does_not_dispatch_restart_when_confirmation_is_cancelled()
    {
        var events = new List<string>();
        var confirmationService = new FakeRestartConfirmationService(shouldConfirm: false, events);

        await MainWindow.RestartFromHomeAsync(
            confirmationService,
            ct =>
            {
                events.Add("restart");
                return Task.CompletedTask;
            },
            owner: null,
            "Restart?",
            TestContext.Current.CancellationToken);

        Assert.Equal(["confirm"], events);
    }

    [Fact]
    public async Task RestartFromHomeAsync_dispatches_restart_after_confirmation()
    {
        var events = new List<string>();
        var confirmationService = new FakeRestartConfirmationService(shouldConfirm: true, events);

        await MainWindow.RestartFromHomeAsync(
            confirmationService,
            ct =>
            {
                events.Add("restart");
                return Task.CompletedTask;
            },
            owner: null,
            "Restart?",
            TestContext.Current.CancellationToken);

        Assert.Equal(["confirm", "restart"], events);
    }

    [Fact]
    public async Task CreateEntryPickerAsync_preselects_persisted_start_for_launch()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"]);
        var source = new FakeEntrySource(opening, branch);
        var store = new FakeStartEntryStore(Option<EntryId>.Some(branch.Id));
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, store);

        var picker = await viewModel.CreateEntryPickerAsync(TestContext.Current.CancellationToken);

        Assert.Equal([opening.Id, branch.Id], picker.EntryOptions.Select(option => option.EntryId).ToArray());
        Assert.Equal(branch.Id, picker.SelectedEntryId);
    }

    [Fact]
    public async Task InitializeAsync_saves_new_start_before_loading_reader_state()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"]);
        var events = new List<string>();
        var source = new FakeEntrySource(opening, branch, events);
        var store = new FakeStartEntryStore(Option<EntryId>.None(), events);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, store);

        await viewModel.InitializeAsync(branch.Id, TestContext.Current.CancellationToken);

        Assert.Equal(["save:2", "load:2"], events);
        Assert.Equal(branch.Id, Assert.Single(store.SavedStarts));
        Assert.Equal(["Branch"], ParagraphTexts(viewModel.Transcript));
        Assert.Empty(viewModel.CurrentChoices);
    }

    [Fact]
    public async Task InitializeConfiguredStartAsync_loads_the_persisted_start_for_a_replacement_session()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"]);
        var events = new List<string>();
        var source = new FakeEntrySource(opening, branch, events);
        var store = new FakeStartEntryStore(Option<EntryId>.Some(branch.Id), events);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, store);

        await viewModel.InitializeConfiguredStartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["save:2", "load:2"], events);
        Assert.Equal(branch.Id, Assert.Single(store.SavedStarts));
        Assert.Equal(["Branch"], ParagraphTexts(viewModel.Transcript));
    }

    [Fact]
    public async Task InitializeAsync_restores_previous_start_when_selected_start_cannot_be_loaded()
    {
        var opening = CreateEntry("1", ["Opening"]);
        var previousStart = CreateEntryId("2");
        var missingStart = CreateEntryId("9");
        var source = new FakeEntrySource(opening);
        var store = new FakeStartEntryStore(Option<EntryId>.Some(previousStart));
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, store);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => viewModel.InitializeAsync(missingStart, TestContext.Current.CancellationToken));

        Assert.False(viewModel.HasStarted);
        Assert.Equal(previousStart, store.CurrentPersistedStart);
    }

    [Fact]
    public async Task InitializeAsync_restores_previous_start_when_initial_load_is_cancelled()
    {
        var opening = CreateEntry("1", ["Opening"]);
        var branch = CreateEntry("2", ["Branch"]);
        var events = new List<string>();
        var source = new FakeEntrySource(opening, branch, events)
            .WithDelayedEntry(branch.Id);
        var store = new FakeStartEntryStore(
            Option<EntryId>.Some(opening.Id),
            events,
            cancelSaveWhenTokenIsCancelled: true);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, store);
        using var shutdown = new CancellationTokenSource();

        var initialization = viewModel.InitializeAsync(branch.Id, shutdown.Token);
        await source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);

        shutdown.Cancel();
        source.ReleaseDelayedEntry(branch.Id);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => initialization);

        Assert.False(viewModel.HasStarted);
        Assert.Equal(opening.Id, store.CurrentPersistedStart);
        Assert.Equal(["save:2", "load:2", "save:1"], events);
    }

    [Fact]
    public async Task InitializeAsync_restores_previous_start_when_initial_load_is_cancelled_after_the_load_succeeds()
    {
        var opening = CreateEntry("1", ["Opening"]);
        var branch = CreateEntry("2", ["Branch"]);
        var events = new List<string>();
        using var shutdown = new CancellationTokenSource();
        var source = new FakeEntrySource(opening, branch, events)
            .WithDelayedEntry(branch.Id)
            .WithCancellationRequestedAfterSuccessfulLoad(branch.Id, shutdown);
        var store = new FakeStartEntryStore(
            Option<EntryId>.Some(opening.Id),
            events,
            cancelSaveWhenTokenIsCancelled: true);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, store);

        var initialization = viewModel.InitializeAsync(branch.Id, shutdown.Token);
        await source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);

        source.ReleaseDelayedEntry(branch.Id);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => initialization);

        Assert.False(viewModel.HasStarted);
        Assert.Equal(opening.Id, store.CurrentPersistedStart);
        Assert.Equal(["save:2", "load:2", "save:1"], events);
    }

    [Fact]
    public async Task DesktopServiceProviderHost_waits_for_initialize_rollback_before_disposing_provider()
    {
        var opening = CreateEntry("1", ["Opening"]);
        var branch = CreateEntry("2", ["Branch"]);
        var events = new List<string>();
        var source = new FakeEntrySource(opening, branch, events)
            .WithDelayedEntry(branch.Id);
        var provider = new FakeDisposableProvider(events);
        var lifetime = new WindowOperationLifetime();
        var providerHost = new DesktopServiceProviderHost(provider, lifetime);
        var store = new BlockingRollbackStartEntryStore(opening.Id, provider, events);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, store);
        var initialization = lifetime.TrackAsync(ct => viewModel.InitializeAsync(branch.Id, ct));

        await source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);

        var disposal = providerHost.DisposeAsync().AsTask();
        await store.WaitForRollbackToStartAsync(TestContext.Current.CancellationToken);

        Assert.False(provider.IsDisposed);
        Assert.False(disposal.IsCompleted);
        Assert.Equal(["save:2", "load:2", "save:1-start"], events);

        store.ReleaseRollback();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => initialization);
        await disposal;

        Assert.True(provider.IsDisposed);
        Assert.Equal(0, provider.DisposeCalls);
        Assert.Equal(1, provider.DisposeAsyncCalls);
        Assert.Equal(opening.Id, store.CurrentPersistedStart);
        Assert.Equal(["save:2", "load:2", "save:1-start", "save:1-complete", "dispose-async"], events);
    }

    [Fact]
    public async Task Navigation_methods_expose_state_derived_transcript_choices_and_history_flags()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeStartEntryStore(Option<EntryId>.None()));

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);

        Assert.False(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
        Assert.Equal(["Opening"], ParagraphTexts(viewModel.Transcript));
        Assert.Equal(["Choose 2"], ChoiceTexts(viewModel.CurrentChoices));

        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        Assert.True(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
        Assert.Equal(["Opening", "Branch"], ParagraphTexts(viewModel.Transcript));
        Assert.Equal(["Choose 3"], ChoiceTexts(viewModel.CurrentChoices));
        Assert.False(viewModel.IsEnding);

        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        Assert.True(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
        Assert.Equal(["Opening", "Branch", "Ending"], ParagraphTexts(viewModel.Transcript));
        Assert.Empty(viewModel.CurrentChoices);
        Assert.True(viewModel.IsEnding);

        await viewModel.GoBackAsync(TestContext.Current.CancellationToken);

        Assert.True(viewModel.CanGoBack);
        Assert.True(viewModel.CanGoForward);
        Assert.Equal(["Opening", "Branch"], ParagraphTexts(viewModel.Transcript));
        Assert.Equal(["Choose 3"], ChoiceTexts(viewModel.CurrentChoices));

        await viewModel.GoForwardAsync(TestContext.Current.CancellationToken);

        Assert.True(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
        Assert.True(viewModel.IsEnding);
        Assert.Equal(["Opening", "Branch", "Ending"], ParagraphTexts(viewModel.Transcript));
    }

    [Fact]
    public async Task BackCommand_and_ForwardCommand_execute_navigation_when_available()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeStartEntryStore(Option<EntryId>.None()));

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        Assert.True(viewModel.BackCommand.CanExecute(null));
        Assert.False(viewModel.ForwardCommand.CanExecute(null));

        viewModel.BackCommand.Execute(null);
        await WaitUntilAsync(() => viewModel.CanGoForward, TestContext.Current.CancellationToken);

        Assert.True(viewModel.CanGoBack);
        Assert.True(viewModel.CanGoForward);
        Assert.Equal(["Opening", "Branch"], ParagraphTexts(viewModel.Transcript));
        Assert.Equal(["Choose 3"], ChoiceTexts(viewModel.CurrentChoices));

        viewModel.ForwardCommand.Execute(null);
        await WaitUntilAsync(
            () => viewModel.IsEnding && !viewModel.CanGoForward && viewModel.Transcript.Length == 3,
            TestContext.Current.CancellationToken);

        Assert.True(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
        Assert.True(viewModel.IsEnding);
        Assert.Equal(["Opening", "Branch", "Ending"], ParagraphTexts(viewModel.Transcript));
    }

    [Fact]
    public async Task BackCommand_and_ForwardCommand_raise_CanExecuteChanged_and_ignore_execution_after_shutdown_cancellation()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeStartEntryStore(Option<EntryId>.None()));
        using var shutdown = new CancellationTokenSource();
        var notifications = new List<string>();

        viewModel.SetOperationCancellationToken(shutdown.Token);
        viewModel.BackCommand.CanExecuteChanged += (_, _) => notifications.Add("back");
        viewModel.ForwardCommand.CanExecuteChanged += (_, _) => notifications.Add("forward");

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        await viewModel.GoBackAsync(TestContext.Current.CancellationToken);

        Assert.True(viewModel.BackCommand.CanExecute(null));
        Assert.True(viewModel.ForwardCommand.CanExecute(null));

        shutdown.Cancel();
        await WaitUntilAsync(
            () => notifications.Count(notification => notification == "back") > 0
                && notifications.Count(notification => notification == "forward") > 0,
            TestContext.Current.CancellationToken);

        Assert.False(viewModel.BackCommand.CanExecute(null));
        Assert.False(viewModel.ForwardCommand.CanExecute(null));

        viewModel.BackCommand.Execute(null);
        viewModel.ForwardCommand.Execute(null);

        Assert.Equal(["Opening", "Branch"], ParagraphTexts(viewModel.Transcript));
        Assert.Equal(["Choose 3"], ChoiceTexts(viewModel.CurrentChoices));
        Assert.Equal([opening.Id, branch.Id, ending.Id], source.LoadedIds);
    }

    [Fact]
    public async Task FollowChoiceAsync_throws_when_target_entry_cannot_be_loaded()
    {
        var missingTarget = CreateEntryId("2");
        var opening = new Entry(
            CreateEntryId("1"),
            ImmutableArray.Create(new Paragraph("Opening")),
            ImmutableArray.Create(new Choice("Choose 2", missingTarget)));
        var source = new FakeEntrySource(opening);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeStartEntryStore(Option<EntryId>.None()));

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken));

        Assert.Equal(["Opening"], ParagraphTexts(viewModel.Transcript));
        Assert.False(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
    }

    [Fact]
    public async Task FollowChoiceAsync_disables_navigation_while_a_load_is_in_flight()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending)
            .WithDelayedEntry(ending.Id);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeStartEntryStore(Option<EntryId>.None()));

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        var followTask = viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        await source.WaitForDelayedLoadToStartAsync(ending.Id, TestContext.Current.CancellationToken);

        Assert.True(viewModel.IsBusy);
        Assert.False(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
        Assert.False(viewModel.CanChoose);
        Assert.False(viewModel.BackCommand.CanExecute(null));

        await viewModel.GoBackAsync(TestContext.Current.CancellationToken);

        source.ReleaseDelayedEntry(ending.Id);
        await followTask;

        Assert.False(viewModel.IsBusy);
        Assert.Equal(["Opening", "Branch", "Ending"], ParagraphTexts(viewModel.Transcript));
        Assert.True(viewModel.CanGoBack);
    }

    [Fact]
    public async Task RestartAsync_reloads_the_current_persisted_start()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending);
        var store = new FakeStartEntryStore(Option<EntryId>.None());
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, store);

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        store.SetPersistedStart(branch.Id);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        await viewModel.RestartAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Branch"], ParagraphTexts(viewModel.Transcript));
        Assert.False(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
        Assert.Equal([opening.Id, branch.Id, ending.Id, branch.Id], source.LoadedIds.ToArray());
    }

    [Fact]
    public async Task GoBackAsync_does_not_change_navigation_state_when_shutdown_has_already_started()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"]);
        var source = new FakeEntrySource(opening, branch);
        var viewModel = new MainWindowViewModel(
            new ReaderController(source),
            source,
            new FakeStartEntryStore(Option<EntryId>.None()));
        using var shutdown = new CancellationTokenSource();

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        shutdown.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => viewModel.GoBackAsync(shutdown.Token));

        Assert.Equal(["Opening", "Branch"], ParagraphTexts(viewModel.Transcript));
        Assert.True(viewModel.CanGoBack);
        Assert.False(viewModel.CanGoForward);
    }

    [Fact]
    public async Task FollowChoiceAsync_cancellation_does_not_append_transcript_after_shutdown_begins()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var ending = CreateEntry("2", ["Ending"]);
        var source = new FakeEntrySource(opening, ending)
            .WithDelayedEntry(ending.Id);
        var viewModel = new MainWindowViewModel(
            new ReaderController(source),
            source,
            new FakeStartEntryStore(Option<EntryId>.None()));
        using var shutdown = new CancellationTokenSource();

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);

        var followTask = viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], shutdown.Token);
        await source.WaitForDelayedLoadToStartAsync(ending.Id, TestContext.Current.CancellationToken);

        shutdown.Cancel();
        source.ReleaseDelayedEntry(ending.Id);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => followTask);
        await WaitUntilAsync(() => !viewModel.IsBusy, TestContext.Current.CancellationToken);

        Assert.Equal(["Opening"], ParagraphTexts(viewModel.Transcript));
        Assert.Equal(["Choose 2"], ChoiceTexts(viewModel.CurrentChoices));
    }

    private static Entry CreateEntry(string code, string[] paragraphs, params string[] targets)
    {
        var id = CreateEntryId(code);

        return new Entry(
            id,
            paragraphs.Select(text => new Paragraph(text)).ToImmutableArray(),
            targets
                .Select(target => new Choice($"Choose {target}", CreateEntryId(target)))
                .ToImmutableArray());
    }

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("Act 1"), new ChapterId("Chapter 1"), new SceneId("Scene 1"), new EntryCode(code));

    private static string[] ParagraphTexts(ImmutableArray<Paragraph> transcript) =>
        transcript.Select(paragraph => paragraph.Text).ToArray();

    private static string[] ChoiceTexts(ImmutableArray<Choice> choices) =>
        choices.Select(choice => choice.Text).ToArray();

    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken ct)
    {
        while (!condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), ct);
        }
    }
}

file sealed class FakeErrorDialogService(List<string> errors) : IErrorDialogService
{
    public Task ShowErrorAsync(string message, CancellationToken ct)
    {
        errors.Add(message);
        return Task.CompletedTask;
    }
}

file sealed class BlockingErrorDialogService(List<string> events) : IErrorDialogService
{
    private readonly TaskCompletionSource _shown = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task ShowErrorAsync(string message, CancellationToken ct)
    {
        events.Add($"error:{message}");
        _shown.TrySetResult();
        await _release.Task.WaitAsync(ct);
        events.Add("error-dismissed");
    }

    public Task WaitUntilShownAsync(CancellationToken ct) => _shown.Task.WaitAsync(ct);

    public void Release() => _release.TrySetResult();
}

file sealed class FakeRestartConfirmationService(bool shouldConfirm, List<string> events) : IRestartConfirmationService
{
    public Task<bool> ConfirmRestartAsync(Avalonia.Controls.Window? owner, string message, CancellationToken ct)
    {
        events.Add("confirm");
        return Task.FromResult(shouldConfirm);
    }
}

file sealed class FakeEntrySource : IEntrySource
{
    private readonly Dictionary<EntryId, Entry> _entries;
    private readonly List<string> _events;
    private readonly Dictionary<EntryId, DelayedLoad> _delayedLoads = [];
    private readonly Dictionary<EntryId, Action> _afterSuccessfulLoads = [];

    public FakeEntrySource(params Entry[] entries)
        : this(entries, [])
    {
    }

    public FakeEntrySource(IEnumerable<Entry> entries, List<string> events)
    {
        _entries = entries.ToDictionary(entry => entry.Id);
        _events = events;
    }

    public FakeEntrySource(Entry first, Entry second, List<string> events)
        : this([first, second], events)
    {
    }

    public FakeEntrySource(Entry first, Entry second, Entry third)
        : this([first, second, third], [])
    {
    }

    public List<EntryId> LoadedIds { get; } = [];

    public FakeEntrySource WithDelayedEntry(EntryId entryId)
    {
        _delayedLoads[entryId] = new DelayedLoad();
        return this;
    }

    public FakeEntrySource WithCancellationRequestedAfterSuccessfulLoad(
        EntryId entryId,
        CancellationTokenSource cancellation)
    {
        ArgumentNullException.ThrowIfNull(cancellation);
        _afterSuccessfulLoads[entryId] = cancellation.Cancel;
        return this;
    }

    public Task WaitForDelayedLoadToStartAsync(EntryId entryId, CancellationToken ct) =>
        _delayedLoads[entryId].Started.Task.WaitAsync(ct);

    public void ReleaseDelayedEntry(EntryId entryId) =>
        _delayedLoads[entryId].Release.TrySetResult();

    public Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken ct) =>
        Task.FromResult(
            Result<ImmutableArray<EntryId>, ReaderError>.Success(
                _entries.Keys.OrderBy(id => id.Code.Value).ToImmutableArray()));

    public Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken ct)
    {
        LoadedIds.Add(id);
        _events.Add($"load:{id.Code.Value}");

        if (_delayedLoads.TryGetValue(id, out var delayedLoad))
        {
            delayedLoad.Started.TrySetResult();
            return WaitForReleaseAsync(delayedLoad, id, ct);
        }

        return Task.FromResult(CreateLoadResult(id));
    }

    private async Task<Result<Entry, ReaderError>> WaitForReleaseAsync(DelayedLoad delayedLoad, EntryId id, CancellationToken ct)
    {
        await delayedLoad.Release.Task.WaitAsync(ct);

        return CreateLoadResult(id);
    }

    private Result<Entry, ReaderError> CreateLoadResult(EntryId id)
    {
        var loadResult = _entries.TryGetValue(id, out var entry)
            ? Result<Entry, ReaderError>.Success(entry)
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

    private sealed class DelayedLoad
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}

file sealed class FakeStartEntryStore(
    Option<EntryId> persistedStart,
    List<string>? events = null,
    bool cancelSaveWhenTokenIsCancelled = false) : IGamebookStartEntryStore
{
    private readonly List<string> _events = events ?? [];
    private Option<EntryId> _persistedStart = persistedStart;

    public List<EntryId> SavedStarts { get; } = [];

    public EntryId? CurrentPersistedStart => _persistedStart.Match<EntryId?>(
        onSome: static entryId => entryId,
        onNone: static () => null);

    public void SetPersistedStart(EntryId entryId) => _persistedStart = Option<EntryId>.Some(entryId);

    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(_persistedStart));

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct)
    {
        if (cancelSaveWhenTokenIsCancelled)
        {
            ct.ThrowIfCancellationRequested();
        }

        _persistedStart = startEntryId;

        startEntryId.Match(
            onSome: entryId =>
            {
                SavedStarts.Add(entryId);
                _events.Add($"save:{entryId.Code.Value}");
                return 0;
            },
            onNone: () => 0);

        return Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
    }
}

file sealed class BlockingRollbackStartEntryStore(
    EntryId previousStart,
    FakeDisposableProvider provider,
    List<string> events) : IGamebookStartEntryStore
{
    private readonly TaskCompletionSource _rollbackStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly TaskCompletionSource _rollbackRelease = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Option<EntryId> _persistedStart = Option<EntryId>.Some(previousStart);

    public EntryId? CurrentPersistedStart => _persistedStart.Match<EntryId?>(
        onSome: static entryId => entryId,
        onNone: static () => null);

    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(_persistedStart));

    public async Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct)
    {
        var entryId = startEntryId.Match(
            onSome: static value => value,
            onNone: static () => throw new InvalidOperationException("This test expects a configured start entry."));

        if (entryId == previousStart)
        {
            events.Add($"save:{entryId.Code.Value}-start");
            Assert.False(provider.IsDisposed);
            _rollbackStarted.TrySetResult();
            await _rollbackRelease.Task.WaitAsync(ct);
            _persistedStart = startEntryId;
            events.Add($"save:{entryId.Code.Value}-complete");
            return Result<Option<EntryId>, ReaderError>.Success(startEntryId);
        }

        _persistedStart = startEntryId;
        events.Add($"save:{entryId.Code.Value}");
        return Result<Option<EntryId>, ReaderError>.Success(startEntryId);
    }

    public Task WaitForRollbackToStartAsync(CancellationToken ct) => _rollbackStarted.Task.WaitAsync(ct);

    public void ReleaseRollback() => _rollbackRelease.TrySetResult();
}

file sealed class FakeDisposableProvider(List<string> events) : IDisposable, IAsyncDisposable
{
    public bool IsDisposed { get; private set; }
    public int DisposeCalls { get; private set; }
    public int DisposeAsyncCalls { get; private set; }

    public void Dispose()
    {
        DisposeCalls++;
        IsDisposed = true;
        events.Add("dispose");
    }

    public ValueTask DisposeAsync()
    {
        DisposeAsyncCalls++;
        IsDisposed = true;
        events.Add("dispose-async");
        return ValueTask.CompletedTask;
    }
}
