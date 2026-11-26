using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Desktop.Services;
using Gamebook.Desktop.ViewModels;
using Gamebook.Desktop.Views;
using Gamebook.Domain.Ids;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;
using Gamebook.UI.Dialogs;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop;

public partial class MainWindow : Window
{
    private const string RestartPrompt = "Restart this story? Your current reading path will be cleared.";

    private readonly MainWindowViewModel viewModel;
    private readonly IRestartConfirmationService restartConfirmationService;
    private readonly UiOperationGuard uiOperationGuard;
    private readonly IWindowOperationLifetime windowOperationLifetime;
    private readonly IWindowFactory windowFactory;
    private readonly IDialogHost dialogHost;
    private readonly ReaderActions actions;
    private readonly ReaderViewportCoordinator viewport;
    private readonly IClassicDesktopStyleApplicationLifetime? desktopLifetime;
    private Func<string, CancellationToken, Task>? switchDatabaseAsync;
    private Task? shutdownTask;
    private bool allowCloseAfterShutdown;
    private bool initialLoadCompleted;

    public MainWindow()
        : this(CreateDesignTimeDependencies())
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IRestartConfirmationService restartConfirmationService,
        UiOperationGuard uiOperationGuard,
        IWindowOperationLifetime windowOperationLifetime,
        GamebookDatabaseUpgradeService databaseUpgradeService,
        ILoggerFactory loggerFactory,
        IWindowFactory? windowFactory = null,
        IDialogHost? dialogHost = null,
        ReaderSessionContext? session = null,
        RecentBookHistory? recentBooks = null)
    {
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        this.restartConfirmationService = restartConfirmationService ?? throw new ArgumentNullException(nameof(restartConfirmationService));
        this.uiOperationGuard = uiOperationGuard ?? throw new ArgumentNullException(nameof(uiOperationGuard));
        this.windowOperationLifetime = windowOperationLifetime ?? throw new ArgumentNullException(nameof(windowOperationLifetime));
        ArgumentNullException.ThrowIfNull(databaseUpgradeService);
        this.loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        this.windowFactory = windowFactory ?? new WindowFactory();
        this.dialogHost = dialogHost ?? new DialogHost();
        Session = session ?? new ReaderSessionContext(Path.Combine(AppContext.BaseDirectory, "data", "gamebook.db"));
        this.viewModel.SetOperationCancellationToken(this.windowOperationLifetime.OperationCancellationToken);
        desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        desktopLifetime?.Exit += OnDesktopExit;
        var bookSelection = new ReaderDatabaseSelectionWorkflow(
            new AvaloniaDatabaseFilePicker(StorageProvider),
            databaseUpgradeService,
            recentBooks);
        actions = new ReaderActions(
            viewModel,
            uiOperationGuard,
            windowOperationLifetime,
            ConfirmRestartAsync,
            new ReaderBookActions(
                (recentPath, ct) => ReaderBookActions.SelectAsync(bookSelection, recentPath, Session.DatabasePath, ct),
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
            dependencies.DatabaseUpgradeService,
            CreateDesignTimeLoggerFactory())
    {
    }

    public ReaderCommands Commands { get; }

    public ReaderActions Actions => actions;

    public ReaderSessionContext Session { get; }

    internal static async Task RestartFromHomeAsync(
        IRestartConfirmationService restartConfirmationService,
        Func<CancellationToken, Task> restartAsync,
        Window? owner,
        string message,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(restartConfirmationService);
        ArgumentNullException.ThrowIfNull(restartAsync);
        ArgumentNullException.ThrowIfNull(message);

        if (await restartConfirmationService.ConfirmRestartAsync(owner, message, ct))
        {
            await restartAsync(ct);
        }
    }

    internal void SetDatabaseSwitcher(Func<string, CancellationToken, Task> switchDatabaseAsync) =>
        this.switchDatabaseAsync = switchDatabaseAsync ?? throw new ArgumentNullException(nameof(switchDatabaseAsync));

    internal async Task PrepareForDatabaseReplacementAsync(CancellationToken ct)
    {
        await viewModel.InitializeConfiguredStartAsync(ct);
        initialLoadCompleted = true;
    }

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
        return new DesignTimeDependencies(
            new MainWindowViewModel(
                new ReaderController(new DesignTimeEntrySource()),
                new DesignTimeEntrySource(),
                new DesignTimeCharacterSource(),
                new DesignTimeStartEntryStore(),
                CreateDesignTimeLoggerFactory(),
                new BusyStateCapabilityFactory(CreateDesignTimeLoggerFactory()),
                windowOperationLifetime),
            new RestartConfirmationService(),
            new UiOperationGuard(new ErrorDialogService()),
            windowOperationLifetime,
            new GamebookDatabaseUpgradeService());
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;
        if (initialLoadCompleted)
        {
            return;
        }

        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        var pickerViewModel = await viewModel.CreateEntryPickerAsync(innerCt);
                        if (IsShuttingDown())
                        {
                            return;
                        }

                        var dialog = windowFactory.Create<EntryPickerDialog>();
                        dialog.DataContext = pickerViewModel;

                        var selectedEntryId = await dialogHost.ShowAsync<EntryId?>(dialog, this, innerCt);
                        if (IsShuttingDown())
                        {
                            return;
                        }

                        if (selectedEntryId is not { } entryId)
                        {
                            Close();
                            return;
                        }

                        var outcome = await actions.StartAsync(entryId);
                        initialLoadCompleted = outcome == UiOperationOutcome.Completed;
                        if (outcome == UiOperationOutcome.Failed && !IsShuttingDown())
                        {
                            Close();
                        }
                    },
                    onFailure: _ =>
                    {
                        if (IsShuttingDown())
                        {
                            return Task.CompletedTask;
                        }

                        Close();
                        return Task.CompletedTask;
                    },
                    cancellationToken: ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void ChoiceButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Choice choice })
        {
            await actions.FollowChoiceAsync(choice);
        }
    }

    private async Task<ConfirmationResult> ConfirmRestartAsync(CancellationToken ct) =>
        await restartConfirmationService.ConfirmRestartAsync(this, RestartPrompt, ct)
            ? ConfirmationResult.Confirmed
            : ConfirmationResult.Cancelled;

    private Task ReplaceBookAsync(string path, CancellationToken ct) =>
        (switchDatabaseAsync ?? throw new InvalidOperationException("Database switching is not available."))(path, ct);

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
        GamebookDatabaseUpgradeService DatabaseUpgradeService);
}
