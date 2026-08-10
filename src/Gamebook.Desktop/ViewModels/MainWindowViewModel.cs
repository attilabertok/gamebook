using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Windows.Input;
using Gamebook.UI;

namespace Gamebook.Desktop.ViewModels;

public sealed class MainWindowViewModel : INotifyPropertyChanged
{
    private readonly ReaderController controller;
    private readonly IEntrySource entrySource;
    private readonly IGamebookStartEntryStore startEntryStore;
    private readonly DelegateCommand backCommand;
    private readonly DelegateCommand forwardCommand;
    private CancellationTokenRegistration operationCancellationRegistration;
    private bool isOperationCancellationRequested;
    private bool isBusy;

    public MainWindowViewModel(
        ReaderController controller,
        IEntrySource entrySource,
        IGamebookStartEntryStore startEntryStore,
        IWindowOperationLifetime? windowOperationLifetime = null)
    {
        this.controller = controller ?? throw new ArgumentNullException(nameof(controller));
        this.entrySource = entrySource ?? throw new ArgumentNullException(nameof(entrySource));
        this.startEntryStore = startEntryStore ?? throw new ArgumentNullException(nameof(startEntryStore));
        var windowOperationLifetime1 = windowOperationLifetime ?? new WindowOperationLifetime();
        backCommand = new DelegateCommand(
            () => windowOperationLifetime1.TrackAsync(GoBackAsync),
            () => CanGoBack);
        forwardCommand = new DelegateCommand(
            () => windowOperationLifetime1.TrackAsync(GoForwardAsync),
            () => CanGoForward);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ImmutableArray<Paragraph> Transcript => controller.State.Current.Transcript;

    public ImmutableArray<Choice> CurrentChoices => controller.State.Current.CurrentChoices;

    public bool CanGoBack => !isOperationCancellationRequested && !IsBusy && controller.State.CanGoBack;

    public bool CanGoForward => !isOperationCancellationRequested && !IsBusy && controller.State.CanGoForward;

    public bool HasStarted => !controller.State.Current.Trail.IsEmpty;

    public bool IsBusy => isBusy || controller.State.IsLoading;

    public bool IsEnding => HasStarted && CurrentChoices.IsEmpty;

    public bool CanChoose => !isOperationCancellationRequested && !IsBusy && !CurrentChoices.IsEmpty;

    public ICommand BackCommand => backCommand;

    public ICommand ForwardCommand => forwardCommand;

    internal void SetOperationCancellationToken(CancellationToken ct)
    {
        operationCancellationRegistration.Dispose();
        isOperationCancellationRequested = ct.IsCancellationRequested;
        operationCancellationRegistration = ct.CanBeCanceled
            ? ct.Register(static state => ((MainWindowViewModel)state!).OnOperationCancellationRequested(), this)
            : default;
        OnOperationAvailabilityChanged();
    }

    public async Task<EntryPickerViewModel> CreateEntryPickerAsync(CancellationToken ct)
    {
        var entryIds = ExpectSuccess(await entrySource.GetEntryIds(ct), "Could not load entry ids.");
        var persistedStart = ExpectSuccess(await startEntryStore.LoadStartEntry(ct), "Could not load the configured start entry.");
        return EntryPickerViewModel.Create(entryIds, persistedStart);
    }

    public async Task InitializeAsync(EntryId selectedStartEntryId, CancellationToken ct)
    {
        if (IsBusy)
        {
            return;
        }

        var previousStart = ExpectSuccess(
            await startEntryStore.LoadStartEntry(ct),
            "Could not load the configured start entry.");

        await RunBusyOperationAsync(
            async () =>
            {
                _ = ExpectSuccess(
                    await startEntryStore.SaveStartEntry(Option<EntryId>.Some(selectedStartEntryId), ct),
                    "Could not save the configured start entry.");

                ExceptionDispatchInfo? initializationFailure = null;

                try
                {
                    await DispatchAndEnsureStateAsync(
                        new StartReading(selectedStartEntryId),
                        state => IsRestartedAt(state, selectedStartEntryId),
                        $"Could not load the configured start entry {FormatEntryId(selectedStartEntryId)}.",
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
    }

    public async Task InitializeConfiguredStartAsync(CancellationToken ct)
    {
        var configuredStart = ExpectSuccess(
            await startEntryStore.LoadStartEntry(ct),
            "Could not load the configured start entry.");
        var selectedStartEntryId = configuredStart.Match(
            onSome: static entryId => entryId,
            onNone: static () => throw new InvalidOperationException(
                "The selected database does not have a configured start entry."));

        await InitializeAsync(selectedStartEntryId, ct);
    }

    public Task FollowChoiceAsync(Choice choice, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(choice);
        if (IsBusy)
        {
            return Task.CompletedTask;
        }

        var expectedTrailLength = controller.State.Current.Trail.Length + 1;

        return RunBusyOperationAsync(() => DispatchAndEnsureStateAsync(
            new FollowEntry(choice.Target),
            state => state.Current.Trail.Length == expectedTrailLength
                && state.Current.Trail[^1].Id == choice.Target,
            $"Could not load the selected choice target {FormatEntryId(choice.Target)}.",
            ct));
    }

    public Task GoBackAsync(CancellationToken ct) =>
        IsBusy ? Task.CompletedTask : DispatchAsync(new GoBack(), ct);

    public Task GoForwardAsync(CancellationToken ct) =>
        IsBusy ? Task.CompletedTask : DispatchAsync(new GoForward(), ct);

    public async Task RestartAsync(CancellationToken ct)
    {
        if (!HasStarted || IsBusy)
        {
            return;
        }

        var persistedStart = ExpectSuccess(
            await startEntryStore.LoadStartEntry(ct),
            "Could not load the configured start entry.");
        var currentStart = controller.State.Current.Trail[0].Id;
        var restartTarget = persistedStart.Match(
            onSome: static entryId => entryId,
            onNone: () => currentStart);

        if (restartTarget == currentStart)
        {
            await RunBusyOperationAsync(() => DispatchAndEnsureStateAsync(
                new Restart(),
                state => IsRestartedAt(state, currentStart),
                $"Could not reload the configured start entry {FormatEntryId(currentStart)}.",
                ct));
            return;
        }

        await RunBusyOperationAsync(() => DispatchAndEnsureStateAsync(
            new StartReading(restartTarget),
            state => IsRestartedAt(state, restartTarget),
            $"Could not reload the configured start entry {FormatEntryId(restartTarget)}.",
            ct));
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

    private async Task RunBusyOperationAsync(Func<Task> operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        SetBusy(true);

        try
        {
            await operation();
        }
        finally
        {
            SetBusy(false);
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
                await startEntryStore.SaveStartEntry(previousStart, CancellationToken.None),
                "Could not restore the previous configured start entry.");
        }
        catch (Exception rollbackFailure)
        {
            initializationFailure.Data["StartEntryRollbackFailure"] = rollbackFailure;
        }
    }

    private void OnReaderStateChanged()
    {
        OnPropertyChanged(nameof(Transcript));
        OnPropertyChanged(nameof(CurrentChoices));
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
        OnPropertyChanged(nameof(HasStarted));
        OnPropertyChanged(nameof(IsBusy));
        OnPropertyChanged(nameof(IsEnding));
        OnPropertyChanged(nameof(CanChoose));
        backCommand.RaiseCanExecuteChanged();
        forwardCommand.RaiseCanExecuteChanged();
    }

    private void SetBusy(bool isBusy)
    {
        if (this.isBusy == isBusy)
        {
            return;
        }

        this.isBusy = isBusy;
        OnReaderStateChanged();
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

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    private static T ExpectSuccess<T>(Result<T, ReaderError> result, string message) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new InvalidOperationException($"{message} {FormatError(error)}"));

    private static string FormatError(ReaderError error) =>
        error switch
        {
            EntryNotFound notFound => $"Missing entry {notFound.Id.Act.Value}/{notFound.Id.Chapter.Value}/{notFound.Id.Scene.Value}/{notFound.Id.Code.Value}.",
            DatabaseFailure failure => failure.Message,
            _ => error.ToString() ?? "Unknown reader error."
        };

    private static bool IsRestartedAt(ReaderState state, EntryId entryId) =>
        state.Current.Trail.Length == 1
        && state.Current.Trail[0].Id == entryId;

    private static string FormatEntryId(EntryId entryId) =>
        $"{entryId.Act.Value}/{entryId.Chapter.Value}/{entryId.Scene.Value}/{entryId.Code.Value}";
}

internal sealed class DelegateCommand(Func<Task> executeAsync, Func<bool>? canExecute = null) : ICommand
{
    private readonly Func<Task> executeAsync = executeAsync ?? throw new ArgumentNullException(nameof(executeAsync));

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        try
        {
            await executeAsync();
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
