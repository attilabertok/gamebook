using Gamebook.Application.Reading;
using Gamebook.Desktop.StartingEntry;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Reading;
using Gamebook.Domain.Reading.Messages;
using Gamebook.UI.Operations;
using Gamebook.UI.Story;
using Gamebook.UI.ViewModels;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Reading;

public sealed partial class MainWindowViewModel :
    ViewModelBase<MainWindowViewModel>,
    IHasBusyState
{
    private readonly ImmutableList<string> dependentProperties = [nameof(CanChoose), nameof(CanGoBack), nameof(CanGoForward)];
    private readonly ReaderController controller;
    private readonly ReaderStartupWorkflow startup;
    private readonly ICharacterSource characterSource;
    private readonly MentionSyntax mentionSyntax;
    private CancellationTokenRegistration operationCancellationRegistration;
    private bool isOperationCancellationRequested;

    public MainWindowViewModel(
        ReaderController controller,
        ReaderStartupWorkflow startup,
        ICharacterSource characterSource,
        IBusyStateCapabilityFactory busyStateCapabilityFactory,
        IWindowOperationLifetime? windowOperationLifetime = null,
        ILogger<MainWindowViewModel>? logger = null,
        MentionSyntax mentionSyntax = MentionSyntax.Legacy)
        : base(logger)
    {
        this.controller = controller ?? throw new ArgumentNullException(nameof(controller));
        this.startup = startup ?? throw new ArgumentNullException(nameof(startup));
        this.characterSource = characterSource ?? throw new ArgumentNullException(nameof(characterSource));
        this.mentionSyntax = mentionSyntax;
        ArgumentNullException.ThrowIfNull(busyStateCapabilityFactory);
        Busy = busyStateCapabilityFactory.Create(nameof(MainWindowViewModel), NotifyBusyChanged);
        if (windowOperationLifetime is not null)
        {
            SetOperationCancellationToken(windowOperationLifetime.OperationCancellationToken);
        }
    }

    public ImmutableArray<Paragraph> Transcript => controller.State.Current.Transcript;

    public ReadingFrame CurrentReadingFrame => controller.State.Current;

    public ImmutableArray<ReadingFrame> ReachableReadingFrames =>
        [controller.State.Current, .. controller.State.Back, .. controller.State.Forward];

    public CharacterPalette Palette { get; private set; } = CharacterPalette.Empty;

    public MentionSyntax MentionSyntax => mentionSyntax;

    public ReaderStoryPresentation StoryPresentation => ReaderStoryProjection.Build(controller.State.Current, Palette, mentionSyntax);

    public ImmutableArray<StoryItemViewModel> Story => StoryPresentation.Items;

    public ImmutableArray<Choice> CurrentChoices => controller.State.Current.CurrentChoices;

    public bool CanGoBack => !isOperationCancellationRequested && !Busy.IsBusy && controller.State.CanGoBack;

    public bool CanGoForward => !isOperationCancellationRequested && !Busy.IsBusy && controller.State.CanGoForward;

    public bool HasStarted => !controller.State.Current.Trail.IsEmpty;

    public bool IsEnding => HasStarted && CurrentChoices.IsEmpty;

    public bool CanChoose => !isOperationCancellationRequested && !Busy.IsBusy && !CurrentChoices.IsEmpty;

    public BusyStateCapability Busy { get; }

    public Task<EntryPickerViewModel> CreateEntryPickerAsync(CancellationToken cancellationToken = default) =>
        startup.CreatePickerAsync(cancellationToken);

    public async Task InitializeAsync(EntryId selectedStartEntryId, CancellationToken cancellationToken = default)
    {
        if (Busy.IsBusy)
        {
            return;
        }

        try
        {
            await startup.InitializeAsync(selectedStartEntryId, Busy, LoadStoryAsync, cancellationToken);
        }
        catch (Exception failure) when (failure.Data[ReaderStartupWorkflow.ErrorMessage.StartEntryRollbackFailure] is Exception rollbackFailure)
        {
            LogRollbackFailure(rollbackFailure);
            throw;
        }

        LogReadingStarted(selectedStartEntryId);

        async Task LoadStoryAsync(CancellationToken token)
        {
            await LoadPaletteAsync(token);
            await DispatchAndEnsureStateAsync(
                new StartReading(selectedStartEntryId),
                state => IsRestartedAt(state, selectedStartEntryId),
                ErrorMessage.CreateStartEntryLoadFailureMessage(selectedStartEntryId),
                token);
        }
    }

    public async Task InitializeConfiguredStartAsync(CancellationToken cancellationToken = default)
    {
        var configuredStart = await startup.LoadStartAsync(cancellationToken);
        var selectedStartEntryId = configuredStart.Match(
            onSome: static entryId => entryId,
            onNone: static () => throw new InvalidOperationException(ErrorMessage.TheSelectedDatabaseDoesNotHaveAConfiguredStartEntry));

        await InitializeAsync(selectedStartEntryId, cancellationToken);
    }

    public Task FollowChoiceAsync(Choice choice, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(choice);
        LogChoiceRequested(choice.Target);
        if (Busy.IsBusy)
        {
            return Task.CompletedTask;
        }

        var expectedTrailLength = controller.State.Current.Trail.Length + 1;

        return Busy.RunAsync(() => DispatchAndEnsureStateAsync(
            new FollowEntry(choice.Target),
            state => state.Current.Trail.Length == expectedTrailLength
                && state.Current.Trail[^1].Id == choice.Target,
            ErrorMessage.CreateChoiceTargetLoadFailureMessage(choice),
            cancellationToken));
    }

    public Task GoBackAsync(CancellationToken cancellationToken = default)
    {
        return Busy.IsBusy ? Task.CompletedTask : DispatchAsync(new GoBack(), cancellationToken);
    }

    public Task GoForwardAsync(CancellationToken cancellationToken = default)
    {
        return Busy.IsBusy ? Task.CompletedTask : DispatchAsync(new GoForward(), cancellationToken);
    }

    public async Task RestartAsync(CancellationToken cancellationToken = default)
    {
        if (!HasStarted || Busy.IsBusy)
        {
            return;
        }

        var persistedStart = await startup.LoadStartAsync(cancellationToken);
        var currentStart = controller.State.Current.Trail[0].Id;
        var restartTarget = persistedStart.Match(
            onSome: static entryId => entryId,
            onNone: () => currentStart);

        if (restartTarget == currentStart)
        {
            await Busy.RunAsync(async () =>
            {
                await LoadPaletteAsync(cancellationToken);
                await DispatchAndEnsureStateAsync(
                    new Restart(),
                    state => IsRestartedAt(state, currentStart),
                    ErrorMessage.CreateStartEntryReloadFailureMessage(currentStart),
                    cancellationToken);
            });
            LogReadingRestarted(restartTarget);
            return;
        }

        await Busy.RunAsync(async () =>
        {
            await LoadPaletteAsync(cancellationToken);
            await DispatchAndEnsureStateAsync(
                new StartReading(restartTarget),
                state => IsRestartedAt(state, restartTarget),
                ErrorMessage.CreateStartEntryReloadFailureMessage(restartTarget),
                cancellationToken);
        });

        LogReadingRestarted(restartTarget);
    }

    internal void SetOperationCancellationToken(CancellationToken cancellationToken = default)
    {
        operationCancellationRegistration.Dispose();
        isOperationCancellationRequested = cancellationToken.IsCancellationRequested;
        operationCancellationRegistration = cancellationToken.CanBeCanceled
            ? cancellationToken.Register(static state => ((MainWindowViewModel)state!).OnOperationCancellationRequested(), this)
            : default;
        OnOperationAvailabilityChanged();
    }

    private static bool IsRestartedAt(ReaderState state, EntryId entryId) =>
        state.Current.Trail.Length == 1
        && state.Current.Trail[0].Id == entryId;

    private void NotifyBusyChanged()
    {
        foreach (var property in dependentProperties)
        {
            OnPropertyChanged(property);
        }

        OnOperationAvailabilityChanged();
    }

    private async Task LoadPaletteAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            Palette = (await characterSource.LoadCharacters(cancellationToken)).Match(
                onSuccess: static characters => new CharacterPalette(characters),
                onFailure: error =>
                {
                    LogPaletteUnavailable(error);
                    return CharacterPalette.Empty;
                });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPaletteLoadFailure(exception);
            Palette = CharacterPalette.Empty;
        }

        OnPropertyChanged(nameof(Palette));
    }

    private async Task DispatchAsync(ReaderMessageBase message, CancellationToken cancellationToken = default)
    {
        _ = await controller.DispatchAsync(message, cancellationToken);
        OnReaderStateChanged();
    }

    private async Task DispatchAndEnsureStateAsync(
        ReaderMessageBase message,
        Func<ReaderState, bool> success,
        string failureMessage,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(success);
        ArgumentNullException.ThrowIfNull(failureMessage);

        await DispatchAsync(message, cancellationToken);

        if (!success(controller.State))
        {
            throw DescribeStateRejection(new InvalidOperationException(failureMessage));
        }
    }

    private void OnReaderStateChanged()
    {
        OnPropertyChanged(nameof(CurrentReadingFrame));
        OnPropertyChanged(nameof(Transcript));
        OnPropertyChanged(nameof(Story));
        OnPropertyChanged(nameof(CurrentChoices));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(HasStarted));
        OnPropertyChanged(nameof(Busy.IsBusy));
        OnPropertyChanged(nameof(IsEnding));
        OnPropertyChanged(nameof(CanChoose));
    }

    private void OnOperationCancellationRequested()
    {
        isOperationCancellationRequested = true;
        OnOperationAvailabilityChanged();
    }

    private void OnOperationAvailabilityChanged()
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(CanChoose));
    }
}
