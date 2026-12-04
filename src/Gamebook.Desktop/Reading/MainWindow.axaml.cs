using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Application.Reading;
using Gamebook.Desktop.BookSelection;
using Gamebook.Desktop.Dialogs;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Reading.DesignTime;
using Gamebook.Desktop.StartingEntry;
using Gamebook.Desktop.Viewport;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.UI.Dialogs;
using Gamebook.UI.Operations;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Reading;

public partial class MainWindow : Window
{
    private const string RestartPrompt = "Restart this story? Your current reading path will be cleared.";

    private readonly MainWindowViewModel viewModel;
    private readonly IRestartConfirmationService restartConfirmationService;
    private readonly IWindowOperationLifetime windowOperationLifetime;
    private readonly IWindowFactory windowFactory;
    private readonly IDialogHost dialogHost;
    private readonly ReaderActions actions;
    private readonly ReaderViewportCoordinator viewport;
    private readonly IClassicDesktopStyleApplicationLifetime? desktopLifetime;
    private Func<string, CancellationToken, Task>? switchDatabaseAsync;
    private Task? shutdownTask;
    private bool allowCloseAfterShutdown;

    public MainWindow()
        : this(CreateDesignTimeDependencies())
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IRestartConfirmationService restartConfirmationService,
        UiOperationGuard uiOperationGuard,
        IWindowOperationLifetime windowOperationLifetime,
        ReaderBookSelectionFactory bookSelectionFactory,
        ILoggerFactory loggerFactory,
        IWindowFactory? windowFactory = null,
        IDialogHost? dialogHost = null,
        ReaderSessionContext? session = null)
    {
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        this.restartConfirmationService = restartConfirmationService ?? throw new ArgumentNullException(nameof(restartConfirmationService));
        this.windowOperationLifetime = windowOperationLifetime ?? throw new ArgumentNullException(nameof(windowOperationLifetime));
        ArgumentNullException.ThrowIfNull(bookSelectionFactory);
        this.loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        this.windowFactory = windowFactory ?? new WindowFactory();
        this.dialogHost = dialogHost ?? new DialogHost();
        Session = session ?? new ReaderSessionContext(Path.Combine(AppContext.BaseDirectory, "data", "gamebook.db"));
        this.viewModel.SetOperationCancellationToken(this.windowOperationLifetime.OperationCancellationToken);
        desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        desktopLifetime?.Exit += OnDesktopExit;
        var bookSelection = bookSelectionFactory.Create(StorageProvider, Session);
        actions = new ReaderActions(
            viewModel,
            uiOperationGuard,
            windowOperationLifetime,
            ConfirmRestartAsync,
            new ReaderBookActions(
                bookSelection.SelectAsync,
                ReplaceBookAsync,
                windowOperationLifetime),
            CreateReaderActionsLogger());
        Commands = new ReaderCommands(actions);

        InitializeComponent();
        RecentBooksMenu.LoadBooks = () => bookSelection.RecentBooks;
        RecentBooksMenu.OpenBookAsync = path => actions.OpenBookAsync(path);
        ReaderWindowLayout.Configure(this);
        DataContext = this.viewModel;
        viewport = new ReaderViewportCoordinator(this, viewModel, actions, windowOperationLifetime);
        AddHandler(KeyDownEvent, OnReaderKeyDown, RoutingStrategies.Tunnel);

        Closing += OnClosing;
        Opened += OnOpened;
    }

    private MainWindow(DesignTimeDependencies dependencies)
        : this(
            dependencies.ViewModel,
            dependencies.RestartConfirmationService,
            dependencies.UiOperationGuard,
            dependencies.WindowOperationLifetime,
            dependencies.BookSelectionFactory,
            CreateDesignTimeLoggerFactory())
    {
    }

    public ReaderCommands Commands { get; }

    public ReaderActions Actions => actions;

    public ReaderSessionContext Session { get; }

    internal void SetDatabaseSwitcher(Func<string, CancellationToken, Task> switchDatabaseAsync) =>
        this.switchDatabaseAsync = switchDatabaseAsync ?? throw new ArgumentNullException(nameof(switchDatabaseAsync));

    internal Task PrepareForDatabaseReplacementAsync(CancellationToken cancellationToken = default) => viewModel.InitializeConfiguredStartAsync(cancellationToken);

    protected override void OnClosed(EventArgs e)
    {
        Closing -= OnClosing;
        Opened -= OnOpened;
        viewport.Dispose();
        RecentBooksMenu.LoadBooks = null;
        RecentBooksMenu.OpenBookAsync = null;
        RemoveHandler(KeyDownEvent, OnReaderKeyDown);
        Commands.Dispose();
        actions.Dispose();
        if (desktopLifetime is not null)
        {
            desktopLifetime.Exit -= OnDesktopExit;
        }

        base.OnClosed(e);
    }

    private static DesignTimeDependencies CreateDesignTimeDependencies()
    {
        var windowOperationLifetime = new WindowOperationLifetime();
        var entries = new DesignTimeEntrySource();
        return new DesignTimeDependencies(
            new MainWindowViewModel(
                new ReaderController(entries),
                new ReaderStartupWorkflow(entries, new DesignTimeStartEntryStore(), CreateDesignTimeLoggerFactory()),
                new DesignTimeCharacterSource(),
                new BusyStateCapabilityFactory(CreateDesignTimeLoggerFactory()),
                windowOperationLifetime),
            new RestartConfirmationService(),
            new UiOperationGuard(new ErrorDialogService()),
            windowOperationLifetime,
            new ReaderBookSelectionFactory(new GamebookDatabaseUpgradeService()));
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;
        try
        {
            var outcome = await actions.StartAsync(ChooseStartingEntryAsync);
            if (outcome == UiOperationOutcome.Failed && !IsShuttingDown())
            {
                Close();
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async Task<Option<EntryId>> ChooseStartingEntryAsync(CancellationToken cancellationToken = default)
    {
        var picker = await viewModel.CreateEntryPickerAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var dialog = windowFactory.Create<EntryPickerDialog>();
        dialog.DataContext = picker;
        var selection = await dialogHost.ShowAsync<EntryId?>(dialog, this, cancellationToken);
        return selection is { } entry ? Option<EntryId>.Some(entry) : Option<EntryId>.None();
    }

    private async void ChooseStartingEntry_Click(object? sender, RoutedEventArgs e) =>
        await actions.StartAsync(ChooseStartingEntryAsync);

    private async void ChoiceButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Choice choice })
        {
            await actions.FollowChoiceAsync(choice);
        }
    }

    private async Task<ConfirmationResult> ConfirmRestartAsync(CancellationToken cancellationToken = default) =>
        await restartConfirmationService.ConfirmRestartAsync(this, RestartPrompt, cancellationToken)
            ? ConfirmationResult.Confirmed
            : ConfirmationResult.Cancelled;

    private Task ReplaceBookAsync(string path, CancellationToken cancellationToken = default) =>
        (switchDatabaseAsync ?? throw new InvalidOperationException("Database switching is not available."))(path, cancellationToken);

    private void OnReaderKeyDown(object? sender, KeyEventArgs args)
    {
        if (!args.Handled)
        {
            args.Handled = ReaderShortcutPolicy.Resolve(args.Key, args.KeyModifiers).Match(Commands.TryExecute, () => false);
        }
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (allowCloseAfterShutdown)
        {
            return;
        }

        e.Cancel = true;
        BeginShutdown();
    }

    private void OnDesktopExit(object? sender, ControlledApplicationLifetimeExitEventArgs e) => BeginShutdown();

    private void BeginShutdown()
    {
        if (shutdownTask is not null)
        {
            return;
        }

        shutdownTask = CloseAfterShutdownAsync();
    }

    private async Task CloseAfterShutdownAsync()
    {
        await windowOperationLifetime.ShutdownAsync();
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (allowCloseAfterShutdown)
            {
                return;
            }

            allowCloseAfterShutdown = true;
            Close();
        });
    }

    private bool IsShuttingDown() => windowOperationLifetime.IsShutdownRequested;

    private sealed record DesignTimeDependencies(
        MainWindowViewModel ViewModel,
        IRestartConfirmationService RestartConfirmationService,
        UiOperationGuard UiOperationGuard,
        IWindowOperationLifetime WindowOperationLifetime,
        ReaderBookSelectionFactory BookSelectionFactory);
}
