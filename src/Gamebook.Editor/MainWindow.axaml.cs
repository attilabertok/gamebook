using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;

namespace Gamebook.Editor;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel viewModel;
    private readonly IDialogService dialogService;
    private readonly UiOperationGuard uiOperationGuard;
    private readonly IWindowOperationLifetime windowOperationLifetime;
    private readonly GamebookDatabaseValidator databaseValidator;
    private readonly GamebookDatabaseCreator databaseCreator;
    private readonly IEditorDraftConfirmationService draftConfirmationService;
    private readonly EditorNavigationService editorNavigationService;
    private readonly EditorDatabaseReplacementCloseAuthorization databaseReplacementCloseAuthorization;
    private readonly IClassicDesktopStyleApplicationLifetime? desktopLifetime;
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private Task? shutdownTask;
    private Task? closeConfirmationTask;
    private bool allowCloseAfterShutdown;
    private Func<string, CancellationToken, Task>? switchDatabaseAsync;
    private bool initialLoadCompleted;

    public MainWindow()
    {
        viewModel = null!;
        dialogService = null!;
        uiOperationGuard = null!;
        windowOperationLifetime = new WindowOperationLifetime();
        databaseValidator = null!;
        databaseCreator = null!;
        draftConfirmationService = null!;
        editorNavigationService = null!;
        databaseReplacementCloseAuthorization = null!;
        desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        desktopLifetime?.Exit += OnDesktopExit;
        InitializeComponent();
        Closing += OnClosing;
    }

    public MainWindow(MainWindowViewModel viewModel, IDialogService dialogService)
        : this(
            viewModel,
            dialogService,
            new UiOperationGuard(dialogService),
            new WindowOperationLifetime(),
            new GamebookDatabaseValidator(),
            new GamebookDatabaseCreator(),
            new EditorDraftConfirmationService())
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IDialogService dialogService,
        UiOperationGuard uiOperationGuard,
        IWindowOperationLifetime windowOperationLifetime,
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
        IWindowOperationLifetime windowOperationLifetime,
        GamebookDatabaseValidator databaseValidator,
        GamebookDatabaseCreator databaseCreator,
        IEditorDraftConfirmationService draftConfirmationService,
        EditorNavigationService editorNavigationService)
    {
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        this.dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        this.uiOperationGuard = uiOperationGuard ?? throw new ArgumentNullException(nameof(uiOperationGuard));
        this.windowOperationLifetime = windowOperationLifetime ??
                                       throw new ArgumentNullException(nameof(windowOperationLifetime));
        this.databaseValidator = databaseValidator ?? throw new ArgumentNullException(nameof(databaseValidator));
        this.databaseCreator = databaseCreator ?? throw new ArgumentNullException(nameof(databaseCreator));
        this.draftConfirmationService = draftConfirmationService
                                        ?? throw new ArgumentNullException(nameof(draftConfirmationService));
        this.editorNavigationService = editorNavigationService
                                       ?? throw new ArgumentNullException(nameof(editorNavigationService));
        databaseReplacementCloseAuthorization = new EditorDatabaseReplacementCloseAuthorization(
            this.editorNavigationService,
            this.viewModel.SaveAsync);
        desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        desktopLifetime?.Exit += OnDesktopExit;
        InitializeComponent();
        CharactersPage.OperationRunner = RunCharacterOperationAsync;
        DataContext = this.viewModel;
        EntryEditor.TargetPickerRequested += EntryEditor_TargetPickerRequested;
        this.viewModel.EntryEditor.TargetOpenRequested += EntryEditor_TargetOpenRequested;
        Closing += OnClosing;
        Opened += OnOpened;
    }

    internal void SetDatabaseSwitcher(Func<string, CancellationToken, Task> switchDatabaseAsync) =>
        this.switchDatabaseAsync = switchDatabaseAsync ?? throw new ArgumentNullException(nameof(switchDatabaseAsync));

    internal async Task PrepareForDatabaseReplacementAsync(CancellationToken ct)
    {
        if (initialLoadCompleted)
        {
            return;
        }

        var loaded = await editorNavigationService.ReloadAsync(
            ReloadEntriesAsync,
            viewModel.SaveAsync,
            this,
            ct);
        if (!loaded)
        {
            throw new InvalidOperationException("The selected database initial load did not complete.");
        }

        initialLoadCompleted = true;
    }

    protected override void OnClosed(EventArgs e)
    {
        Closing -= OnClosing;
        Opened -= OnOpened;
        EntryEditor.TargetPickerRequested -= EntryEditor_TargetPickerRequested;
        viewModel.EntryEditor.TargetOpenRequested -= EntryEditor_TargetOpenRequested;
        if (desktopLifetime is not null)
        {
            desktopLifetime.Exit -= OnDesktopExit;
        }

        base.OnClosed(e);
    }

    private static EntryTreeNodeViewModel? FindEntryTreeNode(
        IEnumerable<EntryTreeNodeViewModel> nodes,
        EntryId id)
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
                    PrepareForDatabaseReplacementAsync,
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void NewButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        _ = await editorNavigationService.CreateNewEntryAsync(
                            CreateNewEntryAsync,
                            viewModel.SaveAsync,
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
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = viewModel.EntryEditor.DisableEditing();

        try
        {
            await windowOperationLifetime.TrackAsync(
                async ct =>
                {
                    var saveLockAcquired = false;
                    try
                    {
                        await saveGate.WaitAsync(ct);
                        saveLockAcquired = true;
                        await uiOperationGuard.RunAsync(
                            async innerCt => _ = await viewModel.SaveAsync(innerCt),
                            ct);
                    }
                    finally
                    {
                        if (saveLockAcquired)
                        {
                            saveGate.Release();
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
            || !viewModel.EntryEditor.IsEditingEnabled
            || !viewModel.EntryEditor.IsExistingEntry)
        {
            return;
        }

        using var editingLock = viewModel.EntryEditor.DisableEditing();
        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        if (!await PrepareDeleteAsync(innerCt)
                            || viewModel.EntryEditor.CurrentEntryId is not { } id
                            || !await dialogService.ConfirmDeleteEntryAsync(this, id, innerCt))
                        {
                            return;
                        }

                        var result = await viewModel.EntryEditor.DeleteAsync(innerCt);
                        var referenceToOpen = await result.Match(
                            onSuccess: _ => CompleteDeletionAsync(innerCt),
                            onFailure: error => HandleDeletionFailureAsync(error, innerCt));

                        if (referenceToOpen is { } referenceId)
                        {
                            _ = await editorNavigationService.NavigateToAsync(
                                referenceId,
                                LoadEntryAsync,
                                viewModel.SaveAsync,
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

    private async Task RunCharacterOperationAsync(Func<CancellationToken, Task> operation)
    {
        if (IsShuttingDown())
        {
            return;
        }

        try
        {
            await windowOperationLifetime.TrackAsync(ct => uiOperationGuard.RunAsync(operation, ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void PreviewButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        EntryId? targetId = null;
        try
        {
            using (viewModel.EntryEditor.DisableEditing())
            {
                await windowOperationLifetime.TrackAsync(
                    ct => uiOperationGuard.RunAsync(
                        async innerCt =>
                        {
                            targetId = await dialogService.ShowPreviewAsync(
                                this,
                                await viewModel.EntryEditor.CreatePreviewAsync(innerCt),
                                innerCt);
                        },
                        ct));
            }

            if (targetId is { } target)
            {
                viewModel.EntryEditor.RequestTargetOpen(new PreviewChoice(string.Empty, target));
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void ValidateGamebookButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = viewModel.EntryEditor.DisableEditing();
        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        var results = await viewModel.ValidateGamebookAsync(
                            (picker, pickerCt) => dialogService.SelectValidationStartEntryAsync(
                                this,
                                picker,
                                pickerCt),
                            innerCt);
                        if (results is null)
                        {
                            return;
                        }

                        var entryToOpen = await dialogService.ShowValidationResultsAsync(
                            this,
                            results,
                            innerCt);
                        if (entryToOpen is not { } entryId)
                        {
                            return;
                        }

                        if (await editorNavigationService.NavigateToAsync(
                            entryId,
                            LoadEntryAsync,
                            viewModel.SaveAsync,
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
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = viewModel.EntryEditor.DisableEditing();
        string? selectedDatabasePath = null;

        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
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
            databaseReplacementCloseAuthorization.Revoke();
        }
    }

    private async void NewDatabaseButton_Click(object? sender, RoutedEventArgs e)
    {
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = viewModel.EntryEditor.DisableEditing();
        string? selectedDatabasePath = null;

        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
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
            databaseReplacementCloseAuthorization.Revoke();
        }
    }

    private Task SelectExistingDatabaseAsync(
        Func<string, Task> selectDatabaseAsync,
        CancellationToken ct) =>
        new EditorDatabaseSelectionWorkflow(
            new AvaloniaDatabaseFilePicker(StorageProvider),
            databaseValidator,
            databaseCreator)
        .OpenAsync(
            viewModel.EntryEditor.HasUnsavedChanges,
            confirmationCt => databaseReplacementCloseAuthorization.AuthorizeAsync(this, confirmationCt),
            (databasePath, _) => selectDatabaseAsync(databasePath),
            ct);

    private Task SelectNewDatabaseAsync(
        Func<string, Task> selectDatabaseAsync,
        CancellationToken ct) =>
        new EditorDatabaseSelectionWorkflow(
            new AvaloniaDatabaseFilePicker(StorageProvider),
            databaseValidator,
            databaseCreator)
        .NewAsync(
            viewModel.EntryEditor.HasUnsavedChanges,
            confirmationCt => databaseReplacementCloseAuthorization.AuthorizeAsync(this, confirmationCt),
            (databasePath, _) => selectDatabaseAsync(databasePath),
            ct);

    private async Task SwitchSelectedDatabaseAsync(string? databasePath)
    {
        if (databasePath is null || IsShuttingDown())
        {
            return;
        }

        await uiOperationGuard.RunAsync(
            ct => (switchDatabaseAsync
                ?? throw new InvalidOperationException("Database switching is not available."))(
                databasePath,
                ct),
            windowOperationLifetime.OperationCancellationToken);
    }

    private async void EntryTree_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not TreeView { SelectedItem: EntryTreeNodeViewModel { EntryId: { } entryId } })
        {
            return;
        }

        if (!viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        try
        {
            var navigated = false;
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        navigated = await editorNavigationService.NavigateToAsync(
                            entryId,
                            LoadEntryAsync,
                            viewModel.SaveAsync,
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
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        using var editingLock = viewModel.EntryEditor.DisableEditing();
        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        var picker = await viewModel.EntryEditor.CreateTargetPickerAsync(innerCt);
                        var dialog = new TargetPickerDialog { DataContext = picker };
                        var result = await dialog.ShowDialogAsync(this, innerCt);
                        if (result is not { } selection)
                        {
                            return;
                        }

                        if (selection.CreatePlaceholder)
                        {
                            if (await viewModel.EntryEditor.CreateMissingTargetAsync(
                                e.Choice,
                                selection.EntryId,
                                innerCt))
                            {
                                await viewModel.RefreshTreeAsync(innerCt);
                            }

                            return;
                        }

                        viewModel.EntryEditor.SetChoiceTarget(e.Choice, selection.EntryId);
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void EntryEditor_TargetOpenRequested(EntryId targetId)
    {
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        try
        {
            var opened = false;
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        opened = await editorNavigationService.NavigateToAsync(
                            targetId,
                            LoadEntryAsync,
                            viewModel.SaveAsync,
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
        await NavigateHistoryAsync(editorNavigationService.GoBackAsync);

    private async void ForwardButton_Click(object? sender, RoutedEventArgs e) =>
        await NavigateHistoryAsync(editorNavigationService.GoForwardAsync);

    private async Task NavigateHistoryAsync(
        Func<
            Func<EntryId, CancellationToken, Task<bool>>,
            Func<CancellationToken, Task<bool>>,
            Window?,
            CancellationToken,
            Task<bool>> navigateAsync)
    {
        if (IsShuttingDown() || !viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        _ = await navigateAsync(
                            LoadEntryAsync,
                            viewModel.SaveAsync,
                            this,
                            innerCt);
                    },
                    ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async Task<bool> LoadEntryAsync(EntryId id, CancellationToken ct)
    {
        var selected = await viewModel.SelectEntryAsync(id, ct);
        if (selected)
        {
            SynchronizeTreeSelection();
        }

        return selected;
    }

    private Task<bool> CreateNewEntryAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        viewModel.NewEntry();
        return Task.FromResult(true);
    }

    private async Task<bool> ReloadEntriesAsync(CancellationToken ct)
    {
        await viewModel.RefreshAsync(ct);
        await viewModel.Characters.RefreshAsync(ct);
        SynchronizeTreeSelection();
        return true;
    }

    private Task<bool> PrepareDeleteAsync(CancellationToken ct) =>
        editorNavigationService.ReloadAsync(
            reloadCt => viewModel.EntryEditor.CurrentEntryId is { } currentEntryId
                ? LoadEntryAsync(currentEntryId, reloadCt)
                : Task.FromResult(false),
            viewModel.SaveAsync,
            this,
            ct);

    private async Task<EntryId?> CompleteDeletionAsync(CancellationToken ct)
    {
        await viewModel.RefreshAsync(ct);
        SynchronizeTreeSelection();
        return null;
    }

    private Task<EntryId?> HandleDeletionFailureAsync(
        EditorError error,
        CancellationToken ct) =>
        error switch
        {
            EntryHasInboundReferences blocked => dialogService.ShowInboundReferencesAsync(
                this,
                blocked.Id,
                blocked.References,
                ct),
            _ => ShowDeleteErrorAsync(ct),
        };

    private async Task<EntryId?> ShowDeleteErrorAsync(CancellationToken ct)
    {
        await dialogService.ShowErrorAsync(viewModel.EntryEditor.ErrorMessage, ct);
        return null;
    }

    private void SynchronizeTreeSelection()
    {
        EntryTree.SelectedItem = viewModel.SelectedEntryId is { } selectedId
            ? FindEntryTreeNode(viewModel.Acts, selectedId)
            : null;
    }

    private bool IsShuttingDown() => windowOperationLifetime.IsShutdownRequested;

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (allowCloseAfterShutdown)
        {
            return;
        }

        e.Cancel = true;
        if (databaseReplacementCloseAuthorization.IsAuthorized)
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
        if (viewModel is null || closeConfirmationTask is not null || shutdownTask is not null)
        {
            return;
        }

        closeConfirmationTask = ConfirmCloseAsync();
    }

    private async Task ConfirmCloseAsync()
    {
        try
        {
            var canClose = false;
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        canClose = await editorNavigationService.CanCloseAsync(
                            viewModel.SaveAsync,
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
            closeConfirmationTask = null;
        }
    }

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
}
