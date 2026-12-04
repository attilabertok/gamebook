using System.ComponentModel;
using Gamebook.Desktop.BookSelection;
using Gamebook.Desktop.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.UI.Dialogs;
using Gamebook.UI.Operations;
using Gamebook.UI.ViewModels;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Navigation;

public sealed partial class ReaderActions : ViewModelBase<ReaderActions>, IDisposable
{
    private readonly MainWindowViewModel model;
    private readonly UiOperationGuard guard;
    private readonly IWindowOperationLifetime lifetime;
    private readonly Func<CancellationToken, Task<ConfirmationResult>> confirmRestartAsync;
    private readonly ReaderBookActions books;
    private readonly CancellationTokenRegistration shutdownRegistration;
    private bool disposed;

    public ReaderActions(
        MainWindowViewModel model,
        UiOperationGuard guard,
        IWindowOperationLifetime lifetime,
        Func<CancellationToken, Task<ConfirmationResult>> confirmRestartAsync,
        ReaderBookActions books,
        ILogger<ReaderActions>? logger = null)
        : base(logger)
    {
        this.model = model ?? throw new ArgumentNullException(nameof(model));
        this.guard = guard ?? throw new ArgumentNullException(nameof(guard));
        this.lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
        this.confirmRestartAsync = confirmRestartAsync ?? throw new ArgumentNullException(nameof(confirmRestartAsync));
        this.books = books ?? throw new ArgumentNullException(nameof(books));
        model.PropertyChanged += OnModelChanged;
        shutdownRegistration = lifetime.OperationCancellationToken.Register(NotifyAvailabilityChanged);
    }

    public event Action<ReaderNavigationStarted>? NavigationStarted;

    public event Action<ReaderNavigationFinished>? NavigationFinished;

    public event Action? AvailabilityChanged;

    public ReaderFeedback Feedback { get; private set; } = ReaderFeedback.Idle;

    public Option<ReaderActionKind> ActiveAction => Feedback.ActiveAction;

    public bool CanStart => CanExecute(ReaderActionKind.Start);

    public bool CanChoose => CanExecute(ReaderActionKind.FollowChoice);

    public bool CanOpenBook => CanExecute(ReaderActionKind.OpenBook);

    public bool CanExecute(ReaderActionKind kind) =>
        IsAvailable() && kind switch
        {
            ReaderActionKind.Start => !model.HasStarted,
            ReaderActionKind.FollowChoice => model.CanChoose,
            ReaderActionKind.Back => model.CanGoBack,
            ReaderActionKind.Forward => model.CanGoForward,
            ReaderActionKind.Restart => model.HasStarted,
            ReaderActionKind.OpenBook => true,
            _ => false,
        };

    public Task<UiOperationOutcome> StartAsync(EntryId entry) =>
        StartAsync(_ => Task.FromResult(Option<EntryId>.Some(entry)));

    public Task<UiOperationOutcome> FollowChoiceAsync(Choice choice) =>
        RunTrackedAsync(ReaderActionKind.FollowChoice, ct => CompleteAsync(model.FollowChoiceAsync(choice, ct)));

    public Task<UiOperationOutcome> BackAsync() =>
        RunTrackedAsync(ReaderActionKind.Back, ct => CompleteAsync(model.GoBackAsync(ct)));

    public Task<UiOperationOutcome> ForwardAsync() =>
        RunTrackedAsync(ReaderActionKind.Forward, ct => CompleteAsync(model.GoForwardAsync(ct)));

    public Task<UiOperationOutcome> RestartAsync() =>
        RunTrackedAsync(ReaderActionKind.Restart, RestartConfirmedAsync);

    public Task<UiOperationOutcome> OpenBookAsync(string? recentPath = null) =>
        CanOpenBook
            ? ExecuteInActionScopeAsync(ReaderActionKind.OpenBook, ct => books.OpenAsync(recentPath, ct), lifetime.OperationCancellationToken)
            : Task.FromResult(UiOperationOutcome.Cancelled);

    public void Dispose()
    {
        disposed = true;
        model.PropertyChanged -= OnModelChanged;
        shutdownRegistration.Dispose();
    }

    internal Task<UiOperationOutcome> StartAsync(Func<CancellationToken, Task<Option<EntryId>>> chooseEntryAsync) =>
        RunTrackedAsync(ReaderActionKind.Start, async ct =>
        {
            var selected = await chooseEntryAsync(ct);
            ct.ThrowIfCancellationRequested();
            return await selected.Match(
                entry => CompleteAsync(model.InitializeAsync(entry, ct)),
                () => Task.FromResult(UiOperationOutcome.Cancelled));
        });

    private static async Task<UiOperationOutcome> CompleteAsync(Task operation)
    {
        await operation;
        return UiOperationOutcome.Completed;
    }

    private bool IsAvailable() =>
        !disposed && !lifetime.IsShutdownRequested && !model.Busy.IsBusy && ActiveAction.Match(_ => false, () => true);

    private async Task<UiOperationOutcome> RunTrackedAsync(ReaderActionKind kind, Func<CancellationToken, Task<UiOperationOutcome>> operation)
    {
        if (!CanExecute(kind))
        {
            return UiOperationOutcome.Cancelled;
        }

        var result = UiOperationOutcome.Cancelled;
        await lifetime.TrackAsync(async ct => result = await ExecuteInActionScopeAsync(kind, operation, ct));
        return result;
    }

    private async Task<UiOperationOutcome> RestartConfirmedAsync(CancellationToken cancellationToken = default) =>
        await confirmRestartAsync(cancellationToken) == ConfirmationResult.Confirmed
            ? await CompleteAsync(model.RestartAsync(cancellationToken))
            : UiOperationOutcome.Cancelled;

    private async Task<UiOperationOutcome> ExecuteAsync(ReaderActionKind kind, Func<CancellationToken, Task<UiOperationOutcome>> operation, CancellationToken cancellationToken = default)
    {
        var before = model.CurrentReadingFrame;
        var outcome = UiOperationOutcome.Failed;
        Feedback = ReaderFeedback.Begin(kind);
        try
        {
            NotifyAvailabilityChanged();
            NavigationStarted?.Invoke(new ReaderNavigationStarted(kind, before));
            var operationOutcome = UiOperationOutcome.Completed;
            var guardedOutcome = await guard.RunWithOutcomeAsync(async innerCt => operationOutcome = await operation(innerCt), cancellationToken: cancellationToken);
            outcome = guardedOutcome == UiOperationOutcome.Completed ? operationOutcome : guardedOutcome;
            return outcome;
        }
        finally
        {
            LogActionFinished(kind, outcome);
            var finished = new ReaderNavigationFinished(kind, outcome, before, model.CurrentReadingFrame);
            Feedback = CanPublishFeedback() ? ReaderFeedback.Complete(finished) : ReaderFeedback.Idle;
            NavigationFinished?.Invoke(finished);
            NotifyAvailabilityChanged();
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs args) => NotifyAvailabilityChanged();

    private bool CanPublishFeedback() => !disposed && !lifetime.IsShutdownRequested;

    private void NotifyAvailabilityChanged()
    {
        OnPropertyChanged(nameof(Feedback));
        OnPropertyChanged(nameof(CanStart));
        OnPropertyChanged(nameof(CanChoose));
        OnPropertyChanged(nameof(CanOpenBook));
        AvailabilityChanged?.Invoke();
    }
}
