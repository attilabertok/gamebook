using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Application.Authoring;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using Gamebook.Infrastructure.Persistence;

namespace Gamebook.Editor;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly IDialogService _dialogService;
    private readonly UiOperationGuard _uiOperationGuard;
    private readonly IEditorWindowOperationLifetime _windowOperationLifetime;
    private readonly GamebookDatabaseValidator _databaseValidator;
    private readonly GamebookDatabaseCreator _databaseCreator;
    private readonly IEditorDraftConfirmationService _draftConfirmationService;
    private readonly EditorNavigationService _editorNavigationService;
    private readonly EditorDatabaseReplacementCloseAuthorization _databaseReplacementCloseAuthorization;
    private readonly IClassicDesktopStyleApplicationLifetime? _desktopLifetime;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private Task? _shutdownTask;
    private Task? _closeConfirmationTask;
    private bool _allowCloseAfterShutdown;
    private Func<string, CancellationToken, Task>? _switchDatabaseAsync;

    public MainWindow()
    {
        _viewModel = null!;
        _dialogService = null!;
        _uiOperationGuard = null!;
        _windowOperationLifetime = new EditorWindowOperationLifetime();
        _databaseValidator = null!;
        _databaseCreator = null!;
        _draftConfirmationService = null!;
        _editorNavigationService = null!;
        _databaseReplacementCloseAuthorization = null!;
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
            new EditorWindowOperationLifetime(),
            new GamebookDatabaseValidator(),
            new GamebookDatabaseCreator(),
            new EditorDraftConfirmationService())
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IDialogService dialogService,
        UiOperationGuard uiOperationGuard,
        IEditorWindowOperationLifetime windowOperationLifetime,
        GamebookDatabaseValidator databaseValidator,
        GamebookDatabaseCreator databaseCreator,
        IEditorDraftConfirmationService draftConfirmationService)
        : this(
            viewModel,
            dialogService,
            uiOperationGuard,
            windowOperationLifetime,
            databaseValidator,
            databaseCreator,
            draftConfirmationService,
            new EditorNavigationService(
                viewModel?.EntryEditor ?? throw new ArgumentNullException(nameof(viewModel)),
                draftConfirmationService))
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IDialogService dialogService,
        UiOperationGuard uiOperationGuard,
        IEditorWindowOperationLifetime windowOperationLifetime,
        GamebookDatabaseValidator databaseValidator,
        GamebookDatabaseCreator databaseCreator,
        IEditorDraftConfirmationService draftConfirmationService,
        EditorNavigationService editorNavigationService)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        _uiOperationGuard = uiOperationGuard ?? throw new ArgumentNullException(nameof(uiOperationGuard));
        _windowOperationLifetime = windowOperationLifetime ??
            throw new ArgumentNullException(nameof(windowOperationLifetime));
        _databaseValidator = databaseValidator ?? throw new ArgumentNullException(nameof(databaseValidator));
        _databaseCreator = databaseCreator ?? throw new ArgumentNullException(nameof(databaseCreator));
        _draftConfirmationService = draftConfirmationService
            ?? throw new ArgumentNullException(nameof(draftConfirmationService));
        _editorNavigationService = editorNavigationService
            ?? throw new ArgumentNullException(nameof(editorNavigationService));
        _databaseReplacementCloseAuthorization = new EditorDatabaseReplacementCloseAuthorization(
            _editorNavigationService,
            _viewModel.SaveAsync);
        _desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        _desktopLifetime?.Exit += OnDesktopExit;
        InitializeComponent();
        DataContext = _viewModel;
        EntryEditor.TargetPickerRequested += EntryEditor_TargetPickerRequested;
        EntryEditor.OpenTargetRequested += EntryEditor_OpenTargetRequested;
        Closing += OnClosing;
        Opened += OnOpened;
    }

    internal void SetDatabaseSwitcher(Func<string, CancellationToken, Task> switchDatabaseAsync) =>
        _switchDatabaseAsync = switchDatabaseAsync ?? throw new ArgumentNullException(nameof(switchDatabaseAsync));

    protected override void OnClosed(EventArgs e)
    {
        Closing -= OnClosing;
        Opened -= OnOpened;
        EntryEditor.TargetPickerRequested -= EntryEditor_TargetPickerRequested;
        EntryEditor.OpenTargetRequested -= EntryEditor_OpenTargetRequested;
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
                    async innerCt =>
                    {
                        _ = await _editorNavigationService.ReloadAsync(
                            ReloadEntriesAsync,
                            _viewModel.SaveAsync,
                            this,
                            innerCt);
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void NewButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        _ = await _editorNavigationService.CreateNewEntryAsync(
                            CreateNewEntryAsync,
                            _viewModel.SaveAsync,
                            this,
                            innerCt);
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void SaveButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = _viewModel.EntryEditor.DisableEditing();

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

    private async void DeleteButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown()
            || !_viewModel.EntryEditor.IsEditingEnabled
            || !_viewModel.EntryEditor.IsExistingEntry)
        {
            return;
        }

        using var editingLock = _viewModel.EntryEditor.DisableEditing();
        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        if (!await PrepareDeleteAsync(innerCt)
                            || _viewModel.EntryEditor.CurrentEntryId is not { } id
                            || !await _dialogService.ConfirmDeleteEntryAsync(this, id, innerCt))
                        {
                            return;
                        }

                        var result = await _viewModel.EntryEditor.DeleteAsync(innerCt);
                        var referenceToOpen = await result.Match(
                            onSuccess: _ => CompleteDeletionAsync(innerCt),
                            onFailure: error => HandleDeletionFailureAsync(error, innerCt));

                        if (referenceToOpen is { } referenceId)
                        {
                            _ = await _editorNavigationService.NavigateToAsync(
                                referenceId,
                                LoadEntryAsync,
                                _viewModel.SaveAsync,
                                this,
                                innerCt);
                        }
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void PreviewButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = _viewModel.EntryEditor.DisableEditing();
        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        var target = await _dialogService.ShowPreviewAsync(
                            this,
                            _viewModel.EntryEditor.CreatePreview(),
                            innerCt);
                        if (target is not { } targetId)
                        {
                            return;
                        }

                        var opened = await _viewModel.EntryEditor.OpenPreviewChoiceAsync(
                            new PreviewChoice(string.Empty, targetId),
                            _editorNavigationService,
                            LoadEntryAsync,
                            _viewModel.SaveAsync,
                            this,
                            innerCt);
                        if (opened)
                        {
                            SynchronizeTreeSelection();
                        }
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void ValidateGamebookButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = _viewModel.EntryEditor.DisableEditing();
        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        var results = await _viewModel.ValidateGamebookAsync(
                            (picker, pickerCt) => _dialogService.SelectValidationStartEntryAsync(
                                this,
                                picker,
                                pickerCt),
                            innerCt);
                        if (results is null)
                        {
                            return;
                        }

                        var entryToOpen = await _dialogService.ShowValidationResultsAsync(
                            this,
                            results,
                            innerCt);
                        if (entryToOpen is not { } entryId)
                        {
                            return;
                        }

                        if (await _editorNavigationService.NavigateToAsync(
                            entryId,
                            LoadEntryAsync,
                            _viewModel.SaveAsync,
                            this,
                            innerCt))
                        {
                            SynchronizeTreeSelection();
                        }
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void OpenDatabaseButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = _viewModel.EntryEditor.DisableEditing();
        string? selectedDatabasePath = null;

        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    innerCt => SelectExistingDatabaseAsync(
                        databasePath =>
                        {
                            selectedDatabasePath = databasePath;
                            return Task.CompletedTask;
                        },
                        innerCt),
                    ct));

            await SwitchSelectedDatabaseAsync(selectedDatabasePath);
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
        finally
        {
            _databaseReplacementCloseAuthorization.Revoke();
        }
    }

    private async void NewDatabaseButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = _viewModel.EntryEditor.DisableEditing();
        string? selectedDatabasePath = null;

        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    innerCt => SelectNewDatabaseAsync(
                        databasePath =>
                        {
                            selectedDatabasePath = databasePath;
                            return Task.CompletedTask;
                        },
                        innerCt),
                    ct));

            await SwitchSelectedDatabaseAsync(selectedDatabasePath);
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
        finally
        {
            _databaseReplacementCloseAuthorization.Revoke();
        }
    }

    private Task SelectExistingDatabaseAsync(
        Func<string, Task> selectDatabaseAsync,
        CancellationToken ct) =>
        new EditorDatabaseSelectionWorkflow(
            new AvaloniaEditorDatabaseFilePicker(StorageProvider),
            _databaseValidator,
            _databaseCreator)
        .OpenAsync(
            _viewModel.EntryEditor.HasUnsavedChanges,
            confirmationCt => _databaseReplacementCloseAuthorization.AuthorizeAsync(this, confirmationCt),
            (databasePath, _) => selectDatabaseAsync(databasePath),
            ct);

    private Task SelectNewDatabaseAsync(
        Func<string, Task> selectDatabaseAsync,
        CancellationToken ct) =>
        new EditorDatabaseSelectionWorkflow(
            new AvaloniaEditorDatabaseFilePicker(StorageProvider),
            _databaseValidator,
            _databaseCreator)
        .NewAsync(
            _viewModel.EntryEditor.HasUnsavedChanges,
            confirmationCt => _databaseReplacementCloseAuthorization.AuthorizeAsync(this, confirmationCt),
            (databasePath, _) => selectDatabaseAsync(databasePath),
            ct);

    private async Task SwitchSelectedDatabaseAsync(string? databasePath)
    {
        if (databasePath is null || IsShuttingDown())
        {
            return;
        }

        await _uiOperationGuard.RunAsync(
            ct => (_switchDatabaseAsync
                ?? throw new InvalidOperationException("Database switching is not available."))(
                databasePath,
                ct),
            _windowOperationLifetime.OperationCancellationToken);
    }

    private async void EntryTree_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not TreeView { SelectedItem: EntryTreeNodeViewModel { EntryId: { } entryId } })
        {
            return;
        }

        if (!_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        try
        {
            var navigated = false;
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        navigated = await _editorNavigationService.NavigateToAsync(
                            entryId,
                            LoadEntryAsync,
                            _viewModel.SaveAsync,
                            this,
                            innerCt);
                    },
                    ct));

            if (!navigated && !IsShuttingDown())
            {
                SynchronizeTreeSelection();
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void EntryEditor_TargetPickerRequested(object? sender, ChoiceDraftEventArgs e)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = _viewModel.EntryEditor.DisableEditing();
        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        var picker = await _viewModel.EntryEditor.CreateTargetPickerAsync(innerCt);
                        var dialog = new TargetPickerDialog { DataContext = picker };
                        var result = await dialog.ShowDialogAsync(this, innerCt);
                        if (result is not { } selection)
                        {
                            return;
                        }

                        if (selection.CreatePlaceholder)
                        {
                            if (await _viewModel.EntryEditor.CreateMissingTargetAsync(
                                e.Choice,
                                selection.EntryId,
                                innerCt))
                            {
                                await _viewModel.RefreshTreeAsync(innerCt);
                            }

                            return;
                        }

                        _viewModel.EntryEditor.SetChoiceTarget(e.Choice, selection.EntryId);
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void EntryEditor_OpenTargetRequested(object? sender, ChoiceDraftEventArgs e)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        try
        {
            var opened = false;
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        opened = await _viewModel.EntryEditor.OpenTargetAsync(
                            e.Choice,
                            _editorNavigationService,
                            LoadEntryAsync,
                            _viewModel.SaveAsync,
                            this,
                            innerCt);
                    },
                    ct));

            if (opened)
            {
                SynchronizeTreeSelection();
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void BackButton_Click(object? sender, RoutedEventArgs e) =>
        await NavigateHistoryAsync(_editorNavigationService.GoBackAsync);

    private async void ForwardButton_Click(object? sender, RoutedEventArgs e) =>
        await NavigateHistoryAsync(_editorNavigationService.GoForwardAsync);

    private async Task NavigateHistoryAsync(
        Func<
            Func<Gamebook.Domain.EntryId, CancellationToken, Task<bool>>,
            Func<CancellationToken, Task<bool>>,
            Window?,
            CancellationToken,
            Task<bool>> navigateAsync)
    {
        if (IsShuttingDown() || !_viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        try
        {
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        _ = await navigateAsync(
                            LoadEntryAsync,
                            _viewModel.SaveAsync,
                            this,
                            innerCt);
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async Task<bool> LoadEntryAsync(Gamebook.Domain.EntryId id, CancellationToken ct)
    {
        var selected = await _viewModel.SelectEntryAsync(id, ct);
        if (selected)
        {
            SynchronizeTreeSelection();
        }

        return selected;
    }

    private Task<bool> CreateNewEntryAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _viewModel.NewEntry();
        return Task.FromResult(true);
    }

    private async Task<bool> ReloadEntriesAsync(CancellationToken ct)
    {
        await _viewModel.RefreshAsync(ct);
        SynchronizeTreeSelection();
        return true;
    }

    private Task<bool> PrepareDeleteAsync(CancellationToken ct) =>
        _editorNavigationService.ReloadAsync(
            reloadCt => _viewModel.EntryEditor.CurrentEntryId is { } currentEntryId
                ? LoadEntryAsync(currentEntryId, reloadCt)
                : Task.FromResult(false),
            _viewModel.SaveAsync,
            this,
            ct);

    private async Task<Gamebook.Domain.EntryId?> CompleteDeletionAsync(CancellationToken ct)
    {
        await _viewModel.RefreshAsync(ct);
        SynchronizeTreeSelection();
        return null;
    }

    private Task<Gamebook.Domain.EntryId?> HandleDeletionFailureAsync(
        EditorError error,
        CancellationToken ct) =>
        error switch
        {
            EntryHasInboundReferences blocked => _dialogService.ShowInboundReferencesAsync(
                this,
                blocked.Id,
                blocked.References,
                ct),
            _ => ShowDeleteErrorAsync(ct)
        };

    private async Task<Gamebook.Domain.EntryId?> ShowDeleteErrorAsync(CancellationToken ct)
    {
        await _dialogService.ShowErrorAsync(_viewModel.EntryEditor.ErrorMessage, ct);
        return null;
    }

    private void SynchronizeTreeSelection()
    {
        EntryTree.SelectedItem = _viewModel.SelectedEntryId is { } selectedId
            ? FindEntryTreeNode(_viewModel.Acts, selectedId)
            : null;
    }

    private static EntryTreeNodeViewModel? FindEntryTreeNode(
        IEnumerable<EntryTreeNodeViewModel> nodes,
        Gamebook.Domain.EntryId id)
    {
        foreach (var node in nodes)
        {
            if (node.EntryId == id)
            {
                return node;
            }

            var descendant = FindEntryTreeNode(node.Children, id);
            if (descendant is not null)
            {
                return descendant;
            }
        }

        return null;
    }

    private bool IsShuttingDown() => _windowOperationLifetime.IsShutdownRequested;

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowCloseAfterShutdown)
        {
            return;
        }

        e.Cancel = true;
        if (_databaseReplacementCloseAuthorization.IsAuthorized)
        {
            BeginShutdown();
            return;
        }

        BeginCloseConfirmation();
    }

    private void OnDesktopExit(object? sender, ControlledApplicationLifetimeExitEventArgs e) =>
        BeginCloseConfirmation();

    private void BeginCloseConfirmation()
    {
        if (_viewModel is null || _closeConfirmationTask is not null || _shutdownTask is not null)
        {
            return;
        }

        _closeConfirmationTask = ConfirmCloseAsync();
    }

    private async Task ConfirmCloseAsync()
    {
        try
        {
            var canClose = false;
            await _windowOperationLifetime.TrackAsync(
                ct => _uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        canClose = await _editorNavigationService.CanCloseAsync(
                            _viewModel.SaveAsync,
                            this,
                            innerCt);
                    },
                    ct));

            if (canClose)
            {
                BeginShutdown();
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
        finally
        {
            _closeConfirmationTask = null;
        }
    }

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