using System.Collections.Immutable;
using AutoFixture;
using FluentAssertions;
using Gamebook.Application;
using Gamebook.Desktop.ViewModels;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.UI;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Tests;

public sealed class ReaderViewModelBehaviorTests
{
    private readonly BusyStateCapabilityFactory busyStateCapabilityFactory = new(NullLoggerFactory.Instance);

    [Fact]
    public async Task UiOperationGuard_reports_exceptions_without_rethrowing()
    {
        var errors = new List<string>();
        var guard = new UiOperationGuard(new FakeErrorDialogService(errors));

        var completed = await guard.RunAsync(
            ct => throw new InvalidOperationException("database locked"),
            cancellationToken: TestContext.Current.CancellationToken);

        completed.Should().BeFalse();
        errors.Should().Equal(["database locked"]);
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

        completed.Should().BeFalse();
        errors.Should().Equal(["startup failed"]);
        failures.Should().Equal(["closed"]);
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

        events.Should().Equal(["error:reader crashed"]);

        errorDialog.Release();
        await completion;

        events.Should().Equal(["error:reader crashed", "error-dismissed", "failure"]);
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

        completed.Should().BeFalse();
        events.Should().Equal(["error:reader crashed"]);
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

        events.Should().Equal(["confirm"]);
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

        events.Should().Equal(["confirm", "restart"]);
    }

    [Fact]
    public async Task CreateEntryPickerAsync_preselects_persisted_start_for_launch()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"]);
        var source = new FakeEntrySource(opening, branch);
        var store = new FakeStartEntryStore(Option<EntryId>.Some(branch.Id));
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), store, NullLoggerFactory.Instance, busyStateCapabilityFactory);

        var picker = await viewModel.CreateEntryPickerAsync(TestContext.Current.CancellationToken);

        picker.EntryOptions.Select(option => option.EntryId).ToArray().Should().Equal([opening.Id, branch.Id]);
        picker.SelectedEntryId.Should().Be(branch.Id);
    }

    [Fact]
    public async Task InitializeAsync_saves_new_start_before_loading_reader_state()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"]);
        var events = new List<string>();
        var source = new FakeEntrySource(opening, branch, events);
        var store = new FakeStartEntryStore(Option<EntryId>.None(), events);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), store, NullLoggerFactory.Instance, busyStateCapabilityFactory);

        await viewModel.InitializeAsync(branch.Id, TestContext.Current.CancellationToken);

        events.Should().Equal(["save:2", "load:2"]);
        store.SavedStarts.Should().ContainSingle().Which.Should().Be(branch.Id);
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Branch"]);
        viewModel.CurrentChoices.Should().BeEmpty();
    }

    [Fact]
    public async Task InitializeConfiguredStartAsync_loads_the_persisted_start_for_a_replacement_session()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"]);
        var events = new List<string>();
        var source = new FakeEntrySource(opening, branch, events);
        var store = new FakeStartEntryStore(Option<EntryId>.Some(branch.Id), events);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), store, NullLoggerFactory.Instance, busyStateCapabilityFactory);

        await viewModel.InitializeConfiguredStartAsync(TestContext.Current.CancellationToken);

        events.Should().Equal(["save:2", "load:2"]);
        store.SavedStarts.Should().ContainSingle().Which.Should().Be(branch.Id);
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Branch"]);
    }

    [Fact]
    public async Task InitializeAsync_restores_previous_start_when_selected_start_cannot_be_loaded()
    {
        var opening = CreateEntry("1", ["Opening"]);
        var previousStart = CreateEntryId("2");
        var missingStart = CreateEntryId("9");
        var source = new FakeEntrySource(opening);
        var store = new FakeStartEntryStore(Option<EntryId>.Some(previousStart));
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), store, NullLoggerFactory.Instance, busyStateCapabilityFactory);

        await FluentActions.Awaiting(() => viewModel.InitializeAsync(missingStart, TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>();

        viewModel.HasStarted.Should().BeFalse();
        store.CurrentPersistedStart.Should().Be(previousStart);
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
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), store, NullLoggerFactory.Instance, busyStateCapabilityFactory);
        using var shutdown = new CancellationTokenSource();

        var initialization = viewModel.InitializeAsync(branch.Id, shutdown.Token);
        await source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);

        shutdown.Cancel();
        source.ReleaseDelayedEntry(branch.Id);
        await FluentActions.Awaiting(() => initialization).Should().ThrowAsync<OperationCanceledException>();

        viewModel.HasStarted.Should().BeFalse();
        store.CurrentPersistedStart.Should().Be(opening.Id);
        events.Should().Equal(["save:2", "load:2", "save:1"]);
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
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), store, NullLoggerFactory.Instance, busyStateCapabilityFactory);

        var initialization = viewModel.InitializeAsync(branch.Id, shutdown.Token);
        await source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);

        source.ReleaseDelayedEntry(branch.Id);
        await FluentActions.Awaiting(() => initialization).Should().ThrowAsync<OperationCanceledException>();

        viewModel.HasStarted.Should().BeFalse();
        store.CurrentPersistedStart.Should().Be(opening.Id);
        events.Should().Equal(["save:2", "load:2", "save:1"]);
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
        var providerHost = new ServiceProviderHost(provider, lifetime);
        var store = new BlockingRollbackStartEntryStore(opening.Id, provider, events);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), store, NullLoggerFactory.Instance, busyStateCapabilityFactory);
        var initialization = lifetime.TrackAsync(ct => viewModel.InitializeAsync(branch.Id, ct));

        await source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);

        var disposal = providerHost.DisposeAsync().AsTask();
        await store.WaitForRollbackToStartAsync(TestContext.Current.CancellationToken);

        provider.IsDisposed.Should().BeFalse();
        disposal.IsCompleted.Should().BeFalse();
        events.Should().Equal(["save:2", "load:2", "save:1-start"]);

        store.ReleaseRollback();
        await FluentActions.Awaiting(() => initialization).Should().ThrowAsync<OperationCanceledException>();
        await disposal;

        provider.IsDisposed.Should().BeTrue();
        provider.DisposeCalls.Should().Be(0);
        provider.DisposeAsyncCalls.Should().Be(1);
        store.CurrentPersistedStart.Should().Be(opening.Id);
        events.Should().Equal(["save:2", "load:2", "save:1-start", "save:1-complete", "dispose-async"]);
    }

    [Fact]
    public async Task Navigation_methods_expose_state_derived_transcript_choices_and_history_flags()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), new FakeStartEntryStore(Option<EntryId>.None()), NullLoggerFactory.Instance, busyStateCapabilityFactory);

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);

        viewModel.CanGoBack.Should().BeFalse();
        viewModel.CanGoForward.Should().BeFalse();
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening"]);
        ChoiceTexts(viewModel.CurrentChoices).Should().Equal(["Choose 2"]);

        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        viewModel.CanGoBack.Should().BeTrue();
        viewModel.CanGoForward.Should().BeFalse();
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch"]);
        ChoiceTexts(viewModel.CurrentChoices).Should().Equal(["Choose 3"]);
        viewModel.IsEnding.Should().BeFalse();

        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        viewModel.CanGoBack.Should().BeTrue();
        viewModel.CanGoForward.Should().BeFalse();
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch", "Ending"]);
        viewModel.CurrentChoices.Should().BeEmpty();
        viewModel.IsEnding.Should().BeTrue();

        await viewModel.GoBackAsync(TestContext.Current.CancellationToken);

        viewModel.CanGoBack.Should().BeTrue();
        viewModel.CanGoForward.Should().BeTrue();
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch"]);
        ChoiceTexts(viewModel.CurrentChoices).Should().Equal(["Choose 3"]);

        await viewModel.GoForwardAsync(TestContext.Current.CancellationToken);

        viewModel.CanGoBack.Should().BeTrue();
        viewModel.CanGoForward.Should().BeFalse();
        viewModel.IsEnding.Should().BeTrue();
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch", "Ending"]);
    }

    [Fact]
    public async Task BackCommand_and_ForwardCommand_execute_navigation_when_available()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), new FakeStartEntryStore(Option<EntryId>.None()), NullLoggerFactory.Instance, busyStateCapabilityFactory);
        using var commandFixture = new ReaderFixture();
        commandFixture.Inject(viewModel);
        using var actions = commandFixture.Freeze<Gamebook.Desktop.Services.ReaderActions>();
        using var commands = commandFixture.Create<Gamebook.Desktop.Services.ReaderCommands>();

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        commands.Back.CanExecute(null).Should().BeTrue();
        commands.Forward.CanExecute(null).Should().BeFalse();

        commands.Back.Execute(null);
        await WaitUntilAsync(() => viewModel.CanGoForward, TestContext.Current.CancellationToken);

        viewModel.CanGoBack.Should().BeTrue();
        viewModel.CanGoForward.Should().BeTrue();
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch"]);
        ChoiceTexts(viewModel.CurrentChoices).Should().Equal(["Choose 3"]);

        commands.Forward.Execute(null);
        await WaitUntilAsync(
            () => viewModel.IsEnding && !viewModel.CanGoForward && viewModel.Transcript.Length == 3,
            TestContext.Current.CancellationToken);

        viewModel.CanGoBack.Should().BeTrue();
        viewModel.CanGoForward.Should().BeFalse();
        viewModel.IsEnding.Should().BeTrue();
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch", "Ending"]);
    }

    [Fact]
    public async Task BackCommand_and_ForwardCommand_raise_CanExecuteChanged_and_ignore_execution_after_shutdown_cancellation()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), new FakeStartEntryStore(Option<EntryId>.None()), NullLoggerFactory.Instance, busyStateCapabilityFactory);
        using var commandFixture = new ReaderFixture();
        commandFixture.Inject(viewModel);
        using var actions = commandFixture.Freeze<Gamebook.Desktop.Services.ReaderActions>();
        using var commands = commandFixture.Create<Gamebook.Desktop.Services.ReaderCommands>();
        using var shutdown = new CancellationTokenSource();
        var notifications = new List<string>();

        viewModel.SetOperationCancellationToken(shutdown.Token);
        commands.Back.CanExecuteChanged += (_, _) => notifications.Add("back");
        commands.Forward.CanExecuteChanged += (_, _) => notifications.Add("forward");

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        await viewModel.GoBackAsync(TestContext.Current.CancellationToken);

        commands.Back.CanExecute(null).Should().BeTrue();
        commands.Forward.CanExecute(null).Should().BeTrue();

        shutdown.Cancel();
        await WaitUntilAsync(
            () => notifications.Count(notification => notification == "back") > 0
                && notifications.Count(notification => notification == "forward") > 0,
            TestContext.Current.CancellationToken);

        commands.Back.CanExecute(null).Should().BeFalse();
        commands.Forward.CanExecute(null).Should().BeFalse();

        commands.Back.Execute(null);
        commands.Forward.Execute(null);

        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch"]);
        ChoiceTexts(viewModel.CurrentChoices).Should().Equal(["Choose 3"]);
        source.LoadedIds.Should().Equal([opening.Id, branch.Id, ending.Id]);
    }

    [Fact]
    public async Task FollowChoiceAsync_throws_when_target_entry_cannot_be_loaded()
    {
        var missingTarget = CreateEntryId("2");
        var opening = new Entry(
            CreateEntryId("1"),
            [new Paragraph("Opening")],
            [new Choice("Choose 2", missingTarget)]);
        var source = new FakeEntrySource(opening);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), new FakeStartEntryStore(Option<EntryId>.None()), NullLoggerFactory.Instance, busyStateCapabilityFactory);

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);

        await FluentActions.Awaiting(() => viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>();

        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening"]);
        viewModel.CanGoBack.Should().BeFalse();
        viewModel.CanGoForward.Should().BeFalse();
    }

    [Fact]
    public async Task FollowChoiceAsync_disables_navigation_while_a_load_is_in_flight()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending)
            .WithDelayedEntry(ending.Id);
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), new FakeStartEntryStore(Option<EntryId>.None()), NullLoggerFactory.Instance, busyStateCapabilityFactory);
        using var commandFixture = new ReaderFixture();
        commandFixture.Inject(viewModel);
        using var actions = commandFixture.Freeze<Gamebook.Desktop.Services.ReaderActions>();
        using var commands = commandFixture.Create<Gamebook.Desktop.Services.ReaderCommands>();

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        var followTask = viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        await source.WaitForDelayedLoadToStartAsync(ending.Id, TestContext.Current.CancellationToken);

        viewModel.Busy.IsBusy.Should().BeTrue();
        viewModel.CanGoBack.Should().BeFalse();
        viewModel.CanGoForward.Should().BeFalse();
        viewModel.CanChoose.Should().BeFalse();
        commands.Back.CanExecute(null).Should().BeFalse();

        await viewModel.GoBackAsync(TestContext.Current.CancellationToken);

        source.ReleaseDelayedEntry(ending.Id);
        await followTask;

        viewModel.Busy.IsBusy.Should().BeFalse();
        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch", "Ending"]);
        viewModel.CanGoBack.Should().BeTrue();
    }

    [Fact]
    public async Task RestartAsync_reloads_the_current_persisted_start()
    {
        var opening = CreateEntry("1", ["Opening"], "2");
        var branch = CreateEntry("2", ["Branch"], "3");
        var ending = CreateEntry("3", ["Ending"]);
        var source = new FakeEntrySource(opening, branch, ending);
        var store = new FakeStartEntryStore(Option<EntryId>.None());
        var viewModel = new MainWindowViewModel(new ReaderController(source), source, new FakeCharacterSource(), store, NullLoggerFactory.Instance, busyStateCapabilityFactory);

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        store.SetPersistedStart(branch.Id);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        await viewModel.RestartAsync(TestContext.Current.CancellationToken);

        ParagraphTexts(viewModel.Transcript).Should().Equal(["Branch"]);
        viewModel.CanGoBack.Should().BeFalse();
        viewModel.CanGoForward.Should().BeFalse();
        source.LoadedIds.ToArray().Should().Equal([opening.Id, branch.Id, ending.Id, branch.Id]);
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
            new FakeCharacterSource(),
            new FakeStartEntryStore(Option<EntryId>.None()),
            NullLoggerFactory.Instance,
            busyStateCapabilityFactory);
        using var shutdown = new CancellationTokenSource();

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        shutdown.Cancel();

        await FluentActions.Awaiting(() => viewModel.GoBackAsync(shutdown.Token)).Should().ThrowAsync<OperationCanceledException>();

        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening", "Branch"]);
        viewModel.CanGoBack.Should().BeTrue();
        viewModel.CanGoForward.Should().BeFalse();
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
            new FakeCharacterSource(),
            new FakeStartEntryStore(Option<EntryId>.None()),
            NullLoggerFactory.Instance,
            busyStateCapabilityFactory);
        using var shutdown = new CancellationTokenSource();

        await viewModel.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);

        var followTask = viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], shutdown.Token);
        await source.WaitForDelayedLoadToStartAsync(ending.Id, TestContext.Current.CancellationToken);

        shutdown.Cancel();
        source.ReleaseDelayedEntry(ending.Id);
        await FluentActions.Awaiting(() => followTask).Should().ThrowAsync<OperationCanceledException>();
        await WaitUntilAsync(() => !viewModel.Busy.IsBusy, TestContext.Current.CancellationToken);

        ParagraphTexts(viewModel.Transcript).Should().Equal(["Opening"]);
        ChoiceTexts(viewModel.CurrentChoices).Should().Equal(["Choose 2"]);
    }

    private static Entry CreateEntry(string code, string[] paragraphs, params string[] targets)
    {
        var id = CreateEntryId(code);

        return new Entry(
            id,
            [.. paragraphs.Select(text => new Paragraph(text))],
            [
                .. targets
                    .Select(target => new Choice($"Choose {target}", CreateEntryId(target)))
            ]);
    }

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("Act 1"), new ChapterId("Chapter 1"), new SceneId("Scene 1"), new EntryCode(code));

    private static string[] ParagraphTexts(ImmutableArray<Paragraph> transcript) =>
        [.. transcript.Select(paragraph => paragraph.Text)];

    private static string[] ChoiceTexts(ImmutableArray<Choice> choices) =>
        [.. choices.Select(choice => choice.Text)];

    private static async Task WaitUntilAsync(Func<bool> condition, CancellationToken ct)
    {
        while (!condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(10), ct);
        }
    }
}
