using System.Runtime.ExceptionServices;
using System.Windows.Input;

using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Domain.Messages;
using Gamebook.UI;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.ViewModels;

public sealed partial class MainWindowViewModel :
    ViewModelBase<MainWindowViewModel>,
    IHasBusyState
{
    private readonly ImmutableList<string> dependentProperties = [nameof(CanChoose), nameof(CanGoBack), nameof(CanGoForward)];
    private readonly ReaderController controller;
    private readonly IEntrySource entrySource;
    private readonly ICharacterSource characterSource;
    private readonly IGamebookStartEntryStore startEntryStore;
    private readonly ILoggerFactory loggerFactory;
    private readonly DelegateCommand backCommand;
    private readonly DelegateCommand forwardCommand;
    private CharacterPalette palette = CharacterPalette.Empty;
    private CancellationTokenRegistration operationCancellationRegistration;
    private bool isOperationCancellationRequested;

    public MainWindowViewModel(
        ReaderController controller,
        IEntrySource entrySource,
        ICharacterSource characterSource,
        IGamebookStartEntryStore startEntryStore,
        ILoggerFactory loggerFactory,
        IBusyStateCapabilityFactory busyStateCapabilityFactory,
        IWindowOperationLifetime? windowOperationLifetime = null,
        ILogger<MainWindowViewModel>? logger = null)
        : base(logger)
    {
        Logger.LogDebug("Creating main window view model");
        this.controller = controller ?? throw new ArgumentNullException(nameof(controller));
        this.entrySource = entrySource ?? throw new ArgumentNullException(nameof(entrySource));
        this.characterSource = characterSource ?? throw new ArgumentNullException(nameof(characterSource));
        this.startEntryStore = startEntryStore ?? throw new ArgumentNullException(nameof(startEntryStore));
        this.loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        ArgumentNullException.ThrowIfNull(busyStateCapabilityFactory);
        Busy = busyStateCapabilityFactory.Create(nameof(MainWindowViewModel), NotifyBusyChanged);
        windowOperationLifetime ??= new WindowOperationLifetime();
        backCommand = new DelegateCommand(
            () => windowOperationLifetime.TrackAsync(GoBackAsync),
            () => CanGoBack);
        forwardCommand = new DelegateCommand(
            () => windowOperationLifetime.TrackAsync(GoForwardAsync),
            () => CanGoForward);
    }

    public ImmutableArray<Paragraph> Transcript => controller.State.Current.Transcript;

    public ImmutableArray<StoryItemViewModel> Story =>
        [
            .. controller.State.Current.Story.Select(item => new StoryItemViewModel(
                item.IsChoice,
                [.. item.Lines.Select(line => new StoryLineViewModel(line.Speaker, line.Text, palette.Resolve(line.Speaker)))])),
        ];

    public ImmutableArray<Choice> CurrentChoices => controller.State.Current.CurrentChoices;

    public bool CanGoBack => !isOperationCancellationRequested && !Busy.IsBusy && controller.State.CanGoBack;

    public bool CanGoForward => !isOperationCancellationRequested && !Busy.IsBusy && controller.State.CanGoForward;

    public bool HasStarted => !controller.State.Current.Trail.IsEmpty;

    public bool IsEnding => HasStarted && CurrentChoices.IsEmpty;

    public bool CanChoose => !isOperationCancellationRequested && !Busy.IsBusy && !CurrentChoices.IsEmpty;

    public ICommand BackCommand => backCommand;

    public ICommand ForwardCommand => forwardCommand;

    public BusyStateCapability Busy { get; }

    public async Task<EntryPickerViewModel> CreateEntryPickerAsync(CancellationToken ct)
    {
        var entryIds = ExpectSuccess(await entrySource.GetEntryIds(ct), ErrorMessage.CouldNotLoadEntryIds);
        var persistedStart = ExpectSuccess(await startEntryStore.LoadStartEntry(ct), ErrorMessage.CouldNotLoadTheConfiguredStartEntry);

        return EntryPickerViewModel.Create(entryIds, persistedStart, loggerFactory.CreateLogger<EntryPickerViewModel>());
    }

    public async Task InitializeAsync(EntryId selectedStartEntryId, CancellationToken ct)
    {
        Logger.LogDebug("Initializing main window view model");
        if (Busy.IsBusy)
        {
            return;
        }

        var previousStart = ExpectSuccess(
            await startEntryStore.LoadStartEntry(ct), ErrorMessage.CouldNotLoadTheConfiguredStartEntry);

        await Busy.RunAsync(
            async () =>
            {
                _ = ExpectSuccess(
                    await startEntryStore.SaveStartEntry(Option<EntryId>.Some(selectedStartEntryId), ct), ErrorMessage.CouldNotSaveTheConfiguredStartEntry);

                ExceptionDispatchInfo? initializationFailure = null;

                try
                {
                    await LoadPaletteAsync(ct);
                    await DispatchAndEnsureStateAsync(
                        new StartReading(selectedStartEntryId),
                        state => IsRestartedAt(state, selectedStartEntryId),
                        ErrorMessage.CreateStartEntryLoadFailureMessage(selectedStartEntryId),
                        ct);
                }
                catch (Exception exception)
                {
                    initializationFailure = ExceptionDispatchInfo.Capture(exception);
                }

                if (initializationFailure is null)
                {
                    return;
                }

                await RestorePreviousStartEntryWithoutMaskingFailureAsync(previousStart, initializationFailure.SourceException);
                initializationFailure.Throw();
            });

        Logger.LogDebug("Main window view model initialized successfully");
    }

    public async Task InitializeConfiguredStartAsync(CancellationToken ct)
    {
        Logger.LogDebug("Initializing main window view model with configured start");
        var configuredStart = ExpectSuccess(
            await startEntryStore.LoadStartEntry(ct), ErrorMessage.CouldNotLoadTheConfiguredStartEntry);
        var selectedStartEntryId = configuredStart.Match(
            onSome: static entryId => entryId,
            onNone: static () => throw new InvalidOperationException(ErrorMessage.TheSelectedDatabaseDoesNotHaveAConfiguredStartEntry));

        await InitializeAsync(selectedStartEntryId, ct);
        Logger.LogDebug("Main window view model initialized successfully with configured start");
    }

    public Task FollowChoiceAsync(Choice choice, CancellationToken ct)
    {
        Logger.LogDebug("Following choice {Choice}", choice);
        ArgumentNullException.ThrowIfNull(choice);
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
            ct));
    }

    public Task GoBackAsync(CancellationToken ct)
    {
        Logger.LogDebug("Going back");
        return Busy.IsBusy ? Task.CompletedTask : DispatchAsync(new GoBack(), ct);
    }

    public Task GoForwardAsync(CancellationToken ct)
    {
        Logger.LogDebug("Going forward");
        return Busy.IsBusy ? Task.CompletedTask : DispatchAsync(new GoForward(), ct);
    }

    public async Task RestartAsync(CancellationToken ct)
    {
        Logger.LogDebug("Restarting");
        if (!HasStarted || Busy.IsBusy)
        {
            return;
        }

        var persistedStart = ExpectSuccess(
            await startEntryStore.LoadStartEntry(ct), ErrorMessage.CouldNotLoadTheConfiguredStartEntry);
        var currentStart = controller.State.Current.Trail[0].Id;
        var restartTarget = persistedStart.Match(
            onSome: static entryId => entryId,
            onNone: () => currentStart);

        if (restartTarget == currentStart)
        {
            await Busy.RunAsync(async () =>
            {
                await LoadPaletteAsync(ct);
                await DispatchAndEnsureStateAsync(
                    new Restart(),
                    state => IsRestartedAt(state, currentStart),
                    ErrorMessage.CreateStartEntryReloadFailureMessage(currentStart),
                    ct);
            });
            return;
        }

        await Busy.RunAsync(async () =>
        {
            await LoadPaletteAsync(ct);
            await DispatchAndEnsureStateAsync(
                new StartReading(restartTarget),
                state => IsRestartedAt(state, restartTarget),
                ErrorMessage.CreateStartEntryReloadFailureMessage(restartTarget),
                ct);
        });

        Logger.LogDebug("Restarted successfully to entry {RestartTarget}", restartTarget);
    }

    internal void SetOperationCancellationToken(CancellationToken ct)
    {
        operationCancellationRegistration.Dispose();
        isOperationCancellationRequested = ct.IsCancellationRequested;
        operationCancellationRegistration = ct.CanBeCanceled
            ? ct.Register(static state => ((MainWindowViewModel)state!).OnOperationCancellationRequested(), this)
            : default;
        OnOperationAvailabilityChanged();
    }

    private static T ExpectSuccess<T>(Result<T, ReaderError> result, string message) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new InvalidOperationException($"{message} {FormatError(error)}"));

    private static string FormatError(ReaderError error) =>
        error switch
        {
            EntryNotFound notFound => ErrorMessage.CreateMissingEntryMessage(notFound),
            DatabaseFailure failure => failure.Message,
            _ => error.ToString() ?? ErrorMessage.UnknownReaderError,
        };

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

    private async Task LoadPaletteAsync(CancellationToken ct)
    {
        try
        {
            palette = (await characterSource.LoadCharacters(ct)).Match(
                onSuccess: static characters => new CharacterPalette(characters),
                onFailure: error =>
                {
                    Logger.LogWarning("Could not load characters; speaker colours are disabled. {Error}", FormatError(error));
                    return CharacterPalette.Empty;
                });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            Logger.LogWarning(exception, "Could not load characters; speaker colours are disabled.");
            palette = CharacterPalette.Empty;
        }
    }

    private async Task DispatchAsync(ReaderMessage message, CancellationToken ct)
    {
        _ = await controller.DispatchAsync(message, ct);
        OnReaderStateChanged();
    }

    private async Task DispatchAndEnsureStateAsync(
        ReaderMessage message,
        Func<ReaderState, bool> success,
        string failureMessage,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(success);
        ArgumentNullException.ThrowIfNull(failureMessage);

        await DispatchAsync(message, ct);

        if (!success(controller.State))
        {
            throw new InvalidOperationException(failureMessage);
        }
    }

    private async Task RestorePreviousStartEntryWithoutMaskingFailureAsync(
        Option<EntryId> previousStart,
        Exception initializationFailure)
    {
        ArgumentNullException.ThrowIfNull(initializationFailure);

        try
        {
            _ = ExpectSuccess(
                await startEntryStore.SaveStartEntry(previousStart, CancellationToken.None), ErrorMessage.CouldNotRestoreThePreviousConfiguredStartEntry);
        }
        catch (Exception rollbackFailure)
        {
            initializationFailure.Data[ErrorMessage.StartEntryRollbackFailure] = rollbackFailure;
        }
    }

    private void OnReaderStateChanged()
    {
        OnPropertyChanged(nameof(Transcript));
        OnPropertyChanged(nameof(Story));
        OnPropertyChanged(nameof(CurrentChoices));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(HasStarted));
        OnPropertyChanged(nameof(Busy.IsBusy));
        OnPropertyChanged(nameof(IsEnding));
        OnPropertyChanged(nameof(CanChoose));
        backCommand.RaiseCanExecuteChanged();
        forwardCommand.RaiseCanExecuteChanged();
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
        backCommand.RaiseCanExecuteChanged();
        forwardCommand.RaiseCanExecuteChanged();
    }
}
