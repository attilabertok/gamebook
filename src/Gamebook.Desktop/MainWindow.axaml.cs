using System.ComponentModel;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.UI;
using Gamebook.Desktop.ViewModels;
using Gamebook.Desktop.Views;
using Gamebook.Infrastructure.Persistence;

namespace Gamebook.Desktop;

public partial class MainWindow : Window
{
    private const string RestartPrompt = "Restart the game? Your current reading path will be cleared.";

    private readonly MainWindowViewModel viewModel;
    private readonly IRestartConfirmationService restartConfirmationService;
    private readonly UiOperationGuard uiOperationGuard;
    private readonly IWindowOperationLifetime windowOperationLifetime;
    private readonly GamebookDatabaseValidator databaseValidator;
    private readonly IClassicDesktopStyleApplicationLifetime? desktopLifetime;
    private Func<string, CancellationToken, Task>? switchDatabaseAsync;
    private Task? shutdownTask;
    private bool allowCloseAfterShutdown;
    private bool initialLoadCompleted;

    public MainWindow()
        : this(CreateDesignTimeDependencies())
    {
    }

    private MainWindow(DesignTimeDependencies dependencies)
        : this(
            dependencies.ViewModel,
            dependencies.RestartConfirmationService,
            dependencies.UiOperationGuard,
            dependencies.WindowOperationLifetime,
            dependencies.DatabaseValidator)
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IRestartConfirmationService restartConfirmationService,
        UiOperationGuard uiOperationGuard,
        IWindowOperationLifetime windowOperationLifetime,
        GamebookDatabaseValidator databaseValidator)
    {
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        this.restartConfirmationService = restartConfirmationService ?? throw new ArgumentNullException(nameof(restartConfirmationService));
        this.uiOperationGuard = uiOperationGuard ?? throw new ArgumentNullException(nameof(uiOperationGuard));
        this.windowOperationLifetime = windowOperationLifetime ?? throw new ArgumentNullException(nameof(windowOperationLifetime));
        this.databaseValidator = databaseValidator ?? throw new ArgumentNullException(nameof(databaseValidator));
        this.viewModel.SetOperationCancellationToken(this.windowOperationLifetime.OperationCancellationToken);
        desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        desktopLifetime?.Exit += OnDesktopExit;
        HomeCommand = new DelegateCommand(RestartFromHomeAsync, () => !IsShuttingDown() && this.viewModel.HasStarted && !this.viewModel.IsBusy);

        InitializeComponent();
        DataContext = this.viewModel;

        Closing += OnClosing;
        Opened += OnOpened;
        this.viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public ICommand HomeCommand { get; }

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
        viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        if (desktopLifetime is not null)
        {
            desktopLifetime.Exit -= OnDesktopExit;
        }

        base.OnClosed(e);
    }

    private async Task RestartFromHomeAsync()
    {
        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    innerCt => RestartFromHomeAsync(restartConfirmationService, viewModel.RestartAsync, this, RestartPrompt, innerCt),
                    cancellationToken: ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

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

                        var dialog = new EntryPickerDialog
                        {
                            DataContext = pickerViewModel
                        };

                        var selectedEntryId = await DialogWindowHost.ShowDialogAsync<EntryId?>(dialog, this, innerCt);
                        if (IsShuttingDown())
                        {
                            return;
                        }

                        if (selectedEntryId is not EntryId entryId)
                        {
                            Close();
                            return;
                        }

                        await viewModel.InitializeAsync(entryId, innerCt);
                        initialLoadCompleted = true;
                    },
                    onFailure: innerCt =>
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
            try
            {
                await windowOperationLifetime.TrackAsync(
                    ct => uiOperationGuard.RunAsync(
                        innerCt => viewModel.FollowChoiceAsync(choice, innerCt),
                        cancellationToken: ct));
            }
            catch (OperationCanceledException) when (IsShuttingDown())
            {
            }
        }
    }

    private async void OpenDatabaseButton_Click(object? sender, RoutedEventArgs e)
    {
        string? selectedDatabasePath = null;

        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    innerCt => SelectDatabaseAsync(
                        databasePath =>
                        {
                            selectedDatabasePath = databasePath;
                            return Task.CompletedTask;
                        },
                        innerCt),
                    cancellationToken: ct));

            if (selectedDatabasePath is not null && !IsShuttingDown())
            {
                await uiOperationGuard.RunAsync(
                    ct => (switchDatabaseAsync
                        ?? throw new InvalidOperationException("Database switching is not available."))(
                        selectedDatabasePath,
                        ct),
                    cancellationToken: windowOperationLifetime.OperationCancellationToken);
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private Task SelectDatabaseAsync(
        Func<string, Task> selectDatabaseAsync,
        CancellationToken ct) =>
        new ReaderDatabaseSelectionWorkflow(
            new AvaloniaReaderDatabaseFilePicker(StorageProvider),
            databaseValidator)
        .OpenAsync(
            (databasePath, _) => selectDatabaseAsync(databasePath),
            ct);

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.HasStarted) or nameof(MainWindowViewModel.IsBusy)
            && HomeCommand is DelegateCommand command)
        {
            command.RaiseCanExecuteChanged();
        }

        if (e.PropertyName == nameof(MainWindowViewModel.Transcript))
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (IsShuttingDown())
                {
                    return;
                }

                TranscriptEndAnchor.BringIntoView();
            });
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

        if (HomeCommand is DelegateCommand command)
        {
            command.RaiseCanExecuteChanged();
        }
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

    private static DesignTimeDependencies CreateDesignTimeDependencies()
    {
        var windowOperationLifetime = new WindowOperationLifetime();
        return new DesignTimeDependencies(
            new MainWindowViewModel(
                new ReaderController(new DesignTimeEntrySource()),
                new DesignTimeEntrySource(),
                new DesignTimeStartEntryStore(),
                windowOperationLifetime),
            new RestartConfirmationService(),
            new UiOperationGuard(new ErrorDialogService()),
            windowOperationLifetime,
            new GamebookDatabaseValidator());
    }

    private sealed record DesignTimeDependencies(
        MainWindowViewModel ViewModel,
        IRestartConfirmationService RestartConfirmationService,
        UiOperationGuard UiOperationGuard,
        IWindowOperationLifetime WindowOperationLifetime,
        GamebookDatabaseValidator DatabaseValidator);
}

file sealed class DesignTimeEntrySource : IEntrySource
{
    public Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, ReaderError>.Success(ImmutableArray<EntryId>.Empty));

    public Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken ct) =>
        Task.FromResult(Result<Entry, ReaderError>.Failure(new EntryNotFound(id)));
}

file sealed class DesignTimeStartEntryStore : IGamebookStartEntryStore
{
    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(Option<EntryId>.None()));

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
}

public interface IRestartConfirmationService
{
    Task<bool> ConfirmRestartAsync(Window? owner, string message, CancellationToken ct);
}

internal sealed class RestartConfirmationService : IRestartConfirmationService
{
    public Task<bool> ConfirmRestartAsync(Window? owner, string message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var confirmed = false;
        var dialog = new Window
        {
            Title = "Restart reader",
            Width = 420,
            Height = 180,
            CanResize = false
        };

        var messageBlock = new TextBlock
        {
            Text = message,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };

        var confirmButton = new Button
        {
            Content = "Restart",
            IsDefault = true,
            MinWidth = 96
        };
        confirmButton.Click += (_, _) =>
        {
            confirmed = true;
            dialog.Close(true);
        };

        var cancelButton = new Button
        {
            Content = "Cancel",
            IsCancel = true,
            MinWidth = 96
        };
        cancelButton.Click += (_, _) =>
        {
            confirmed = false;
            dialog.Close(false);
        };

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 16,
            Children =
            {
                messageBlock,
                new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                    Spacing = 8,
                    Children =
                    {
                        cancelButton,
                        confirmButton
                    }
                }
            }
        };

        return DialogWindowHost.ShowConfirmationAsync(dialog, owner, () => confirmed, ct);
    }
}