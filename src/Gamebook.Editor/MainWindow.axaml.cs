using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly IDialogService _dialogService;
    private readonly UiOperationGuard _uiOperationGuard;
    private readonly IEditorWindowOperationLifetime _windowOperationLifetime;
    private readonly IClassicDesktopStyleApplicationLifetime? _desktopLifetime;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private Task? _shutdownTask;
    private bool _allowCloseAfterShutdown;

    public MainWindow()
    {
        _viewModel = null!;
        _dialogService = null!;
        _uiOperationGuard = null!;
        _windowOperationLifetime = new EditorWindowOperationLifetime();
        _desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        _desktopLifetime?.Exit += OnDesktopExit;
        InitializeComponent();
        Closing += OnClosing;
    }

    public MainWindow(MainWindowViewModel viewModel, IDialogService dialogService)
        : this(
            viewModel,
            dialogService,
            new UiOperationGuard(dialogService),
            new EditorWindowOperationLifetime())
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IDialogService dialogService,
        UiOperationGuard uiOperationGuard,
        IEditorWindowOperationLifetime windowOperationLifetime)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        _uiOperationGuard = uiOperationGuard ?? throw new ArgumentNullException(nameof(uiOperationGuard));
        _windowOperationLifetime = windowOperationLifetime ??
            throw new ArgumentNullException(nameof(windowOperationLifetime));
        _desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        _desktopLifetime?.Exit += OnDesktopExit;
        InitializeComponent();
        DataContext = _viewModel;
        Closing += OnClosing;
        Opened += OnOpened;
    }

    protected override void OnClosed(EventArgs e)
    {
        Closing -= OnClosing;
        Opened -= OnOpened;
        if (_desktopLifetime is not null)
        {
            _desktopLifetime.Exit -= OnDesktopExit;
        }

        base.OnClosed(e);
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;

        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    _viewModel.RefreshAsync,
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private void NewButton_Click(object? sender, RoutedEventArgs e)
    {
        if (!IsShuttingDown())
        {
            _viewModel.NewEntry();
        }
    }

    private async void SaveButton_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            await _windowOperationLifetime.TrackAsync(
                async ct =>
                {
                    var saveLockAcquired = false;
                    try
                    {
                        await _saveGate.WaitAsync(ct);
                        saveLockAcquired = true;
                        await _uiOperationGuard.RunAsync(
                            async innerCt => _ = await _viewModel.SaveAsync(innerCt),
                            ct);
                    }
                    finally
                    {
                        if (saveLockAcquired)
                        {
                            _saveGate.Release();
                        }
                    }
                });
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void EntryTree_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not TreeView { SelectedItem: EntryTreeNodeViewModel { EntryId: { } entryId } })
        {
            return;
        }

        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    innerCt => _viewModel.SelectEntryAsync(entryId, innerCt),
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private bool IsShuttingDown() => _windowOperationLifetime.IsShutdownRequested;

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowCloseAfterShutdown)
        {
            return;
        }

        e.Cancel = true;
        BeginShutdown();
    }

    private void OnDesktopExit(object? sender, ControlledApplicationLifetimeExitEventArgs e) => BeginShutdown();

    private void BeginShutdown()
    {
        if (_shutdownTask is not null)
        {
            return;
        }

        _shutdownTask = CloseAfterShutdownAsync();
    }

    private async Task CloseAfterShutdownAsync()
    {
        await _windowOperationLifetime.ShutdownAsync();
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if (_allowCloseAfterShutdown)
            {
                return;
            }

            _allowCloseAfterShutdown = true;
            Close();
        });
    }
}