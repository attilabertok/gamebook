using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Entries;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Navigation.EntryBrowser;
using Gamebook.Editor.TargetSelection;
using Gamebook.UI.Windowing;
using Microsoft.FeatureManagement;

namespace Gamebook.Editor.Workspace;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel viewModel;
    private readonly WorkspaceSidebar workspaceSidebar;
    private readonly EditorAuthoringActions authoringActions;
    private readonly IDialogService dialogService;
    private readonly UiOperationGuard uiOperationGuard;
    private readonly IWindowOperationLifetime windowOperationLifetime;
    private readonly EditorDatabaseSelectionWorkflow bookSelection;
    private readonly IEditorDraftConfirmationService draftConfirmationService;
    private readonly EditorNavigationService editorNavigationService;
    private readonly EditorNavigationContext navigationContext;
    private readonly EditorDatabaseReplacementCloseAuthorization databaseReplacementCloseAuthorization;
    private readonly IClassicDesktopStyleApplicationLifetime? desktopLifetime;
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private IVariantFeatureManager? featureManager;
    private Task? shutdownTask;
    private Task? closeConfirmationTask;
    private bool allowCloseAfterShutdown;
    private Func<string, CancellationToken, Task>? switchDatabaseAsync;
    private bool initialLoadCompleted;
    private int activeWorkspaceIndex;
    private EntryTreeSelection treeSelection = null!;

    public MainWindow()
    {
        viewModel = null!;
        authoringActions = null!;
        dialogService = null!;
        uiOperationGuard = null!;
        windowOperationLifetime = new WindowOperationLifetime();
        bookSelection = null!;
        draftConfirmationService = null!;
        editorNavigationService = null!;
        navigationContext = null!;
        databaseReplacementCloseAuthorization = null!;
        desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        desktopLifetime?.Exit += OnDesktopExit;
        InitializeComponent();
        workspaceSidebar = CharactersPage.ShareSidebarWith(this, EntriesWorkspace);
        treeSelection = new EntryTreeSelection(EntryTree);
        Closing += OnClosing;
    }

    public MainWindow(MainWindowViewModel viewModel, IDialogService dialogService)
        : this(
            viewModel,
            dialogService,
            new UiOperationGuard(dialogService),
            new WindowOperationLifetime(),
            EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
            new EditorDraftConfirmationService())
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IDialogService dialogService,
        UiOperationGuard uiOperationGuard,
        IWindowOperationLifetime windowOperationLifetime,
        Func<IStorageProvider, EditorDatabaseSelectionWorkflow> createBookSelection,
        IEditorDraftConfirmationService draftConfirmationService)
        : this(
            viewModel,
            dialogService,
            uiOperationGuard,
            windowOperationLifetime,
            createBookSelection,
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
        Func<IStorageProvider, EditorDatabaseSelectionWorkflow> createBookSelection,
        IEditorDraftConfirmationService draftConfirmationService,
        EditorNavigationService editorNavigationService)
    {
        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        this.dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        authoringActions = new EditorAuthoringActions(viewModel, dialogService);
        this.uiOperationGuard = uiOperationGuard ?? throw new ArgumentNullException(nameof(uiOperationGuard));
        this.windowOperationLifetime = windowOperationLifetime ??
                                       throw new ArgumentNullException(nameof(windowOperationLifetime));
        ArgumentNullException.ThrowIfNull(createBookSelection);
        bookSelection = createBookSelection(StorageProvider);
        this.draftConfirmationService = draftConfirmationService
                                        ?? throw new ArgumentNullException(nameof(draftConfirmationService));
        this.editorNavigationService = editorNavigationService
                                       ?? throw new ArgumentNullException(nameof(editorNavigationService));
        navigationContext = new EditorNavigationContext(LoadEntryAsync, viewModel.SaveAsync, this);
        databaseReplacementCloseAuthorization = new EditorDatabaseReplacementCloseAuthorization(
            this.editorNavigationService,
            navigationContext);
        desktopLifetime = Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        desktopLifetime?.Exit += OnDesktopExit;
        InitializeComponent();
        RecentBooksMenu.LoadBooks = () => bookSelection.RecentBooks;
        RecentBooksMenu.OpenBookAsync = OpenBookAsync;
        workspaceSidebar = CharactersPage.ShareSidebarWith(this, EntriesWorkspace);
        treeSelection = new EntryTreeSelection(EntryTree);
        CharactersPage.OperationRunner = RunCharacterOperationAsync;
        WindowSizing.FitMainWindowContentToAvailableScreen(this);
        this.viewModel.AttachNavigation(this.editorNavigationService);
        DataContext = this.viewModel;
        EntryEditor.SetChoiceLayoutPending();
        EntryEditor.TargetPickerRequested += EntryEditor_TargetPickerRequested;
        EntryEditor.ProseHelpRequested += EntryEditor_ProseHelpRequested;
        EntryEditor.CharacterNamesProvider = () => this.viewModel.Characters.Items.Select(item => item.Name.Value);
        CharactersPage.EntryOpenRequested += CharacterReference_OpenRequested;
        this.viewModel.EntryEditor.TargetOpenRequested += EntryEditor_TargetOpenRequested;
        Closing += OnClosing;
        Opened += OnOpened;
    }

    internal string DatabasePath => viewModel.DatabasePath;

    private DraftState BookDraftState => viewModel.EntryEditor.HasUnsavedChanges || viewModel.Characters.HasPendingColour
        ? DraftState.Unsaved
        : DraftState.Clean;

    internal void ConfigureFeatureManager(IVariantFeatureManager manager) =>
        featureManager = manager ?? throw new ArgumentNullException(nameof(manager));

    internal void SetDatabaseSwitcher(Func<string, CancellationToken, Task> switchDatabaseAsync) =>
        this.switchDatabaseAsync = switchDatabaseAsync ?? throw new ArgumentNullException(nameof(switchDatabaseAsync));

    internal async Task PrepareForDatabaseReplacementAsync(CancellationToken cancellationToken = default)
    {
        if (initialLoadCompleted)
        {
            return;
        }

        var choiceLayoutEnabled = featureManager is not null
            && await featureManager.IsEnabledAsync("CHOICE_LAYOUT", cancellationToken);
        EntryEditor.ConfigureChoiceLayout(choiceLayoutEnabled);

        var loaded = await editorNavigationService.ReloadAsync(
            ReloadEntriesAsync,
            navigationContext,
            cancellationToken);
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
        RecentBooksMenu.LoadBooks = null;
        RecentBooksMenu.OpenBookAsync = null;
        EntryEditor.TargetPickerRequested -= EntryEditor_TargetPickerRequested;
        EntryEditor.ProseHelpRequested -= EntryEditor_ProseHelpRequested;
        viewModel.EntryEditor.TargetOpenRequested -= EntryEditor_TargetOpenRequested;
        if (desktopLifetime is not null)
        {
            desktopLifetime.Exit -= OnDesktopExit;
        }

        base.OnClosed(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled)
        {
            return;
        }

        e.Handled = EditorShortcuts.Resolve(e.Key, e.KeyModifiers, CurrentWorkspace(), CurrentSaveAvailability()).Match(
            shortcut =>
            {
                ExecuteShortcut(shortcut, e);
                return true;
            },
            () => false);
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
                    cancellationToken: ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void NewButton_Click(object? sender, RoutedEventArgs e) =>
        await CreateEntryAtAsync(viewModel.SelectedCreationContext);

    private async void NewChapterButton_Click(object? sender, RoutedEventArgs e) =>
        await CreateEntryAtAsync(viewModel.SelectedCreationContext.NewChapter());

    private async void NewSceneButton_Click(object? sender, RoutedEventArgs e) =>
        await CreateEntryAtAsync(viewModel.SelectedCreationContext.NewScene());

    private async Task CreateEntryAtAsync(EntryCreationContext context)
    {
        if (!CanEditEntry())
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
                            creationCt =>
                            {
                                creationCt.ThrowIfCancellationRequested();
                                viewModel.NewEntry(context);
                                EntryEditor.FocusCreationField();
                                return Task.FromResult(true);
                            },
                            navigationContext,
                            innerCt);
                    },
                    cancellationToken: ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void SaveButton_Click(object? sender, RoutedEventArgs e) => await SaveEntryAsync();

    private async void SaveAndNewButton_Click(object? sender, RoutedEventArgs e) => await SaveEntryAsync(AfterSaveAction.CreateNextEntry);

    private async Task SaveEntryAsync(AfterSaveAction afterSave = AfterSaveAction.StayOnEntry)
    {
        if (!CanEditEntry())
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
                            async innerCt =>
                            {
                                if (await viewModel.SaveAsync(innerCt))
                                {
                                    if (afterSave == AfterSaveAction.CreateNextEntry)
                                    {
                                        viewModel.NewEntry();
                                        EntryEditor.FocusEntryCode();
                                    }
                                }
                                else
                                {
                                    EntryEditor.FocusFirstError();
                                }
                            },
                            cancellationToken: ct);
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
        if (!CanDeleteEntry())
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
                                navigationContext,
                                innerCt);
                        }
                    },
                    cancellationToken: ct));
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
            await windowOperationLifetime.TrackAsync(ct => uiOperationGuard.RunAsync(operation, cancellationToken: ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void PreviewButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAuthoringActionAsync(ct => authoringActions.PreviewAsync(this, ct));

    private async Task RunAuthoringActionAsync(Func<CancellationToken, Task<Domain.Foundation.Option<EditorNavigationIntentBase>>> action)
    {
        if (!CanEditEntry())
        {
            return;
        }

        var navigation = Domain.Foundation.Option<EditorNavigationIntentBase>.None();
        try
        {
            using (viewModel.EntryEditor.DisableEditing())
            {
                await windowOperationLifetime.TrackAsync(ct => uiOperationGuard.RunAsync(async innerCt => navigation = await action(innerCt), cancellationToken: ct));
            }

            await navigation.Match(ExecuteNavigationIntentAsync, () => Task.CompletedTask);
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private Task ExecuteNavigationIntentAsync(EditorNavigationIntentBase intent) => intent switch
    {
        EditorNavigationIntentBase.EditEntry edit => OpenEntryAsync(edit.Target),
        EditorNavigationIntentBase.OpenCharacter character => OpenCharacterAsync(character.Name),
        _ => Task.CompletedTask,
    };

    private Task OpenCharacterAsync(string name) => RunCharacterOperationAsync(async ct =>
    {
        if (await viewModel.Characters.TrySelectByNameAsync(name, this, ct))
        {
            WorkspaceTabs.SelectedIndex = 1;
        }
    });

    private async void PlaytestButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAuthoringActionAsync(ct => authoringActions.PlaytestAsync(this, ct));

    private async void ValidateGamebookButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAuthoringActionAsync(ct => authoringActions.ValidateAsync(this, ct));

    private async void OpenDatabaseButton_Click(object? sender, RoutedEventArgs e) =>
        await OpenBookAsync();

    private Task OpenBookAsync(string? recentPath = null) =>
        ChangeBookAsync((attempt, ct) => recentPath is null
            ? bookSelection.OpenAsync(attempt, ct)
            : bookSelection.OpenPathAsync(recentPath, attempt, ct));

    private async void NewDatabaseButton_Click(object? sender, RoutedEventArgs e) =>
        await ChangeBookAsync(bookSelection.NewAsync);

    private async Task ChangeBookAsync(Func<EditorBookSwitch, CancellationToken, Task> selectBookAsync)
    {
        if (!CanEditEntry())
        {
            return;
        }

        using var editingLock = viewModel.EntryEditor.DisableEditing();
        string? selectedDatabasePath = null;
        var attempt = new EditorBookSwitch(
            BookDraftState,
            AuthorizeDatabaseReplacementAsync,
            (path, _) =>
            {
                selectedDatabasePath = path;
                return Task.CompletedTask;
            },
            viewModel.DatabasePath);

        try
        {
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    innerCt => selectBookAsync(attempt, innerCt),
                    cancellationToken: ct));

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
            cancellationToken: windowOperationLifetime.OperationCancellationToken);
    }

    private async void CharacterReference_OpenRequested(EntryId id)
    {
        if (!await ConfirmCharacterExitAsync())
        {
            return;
        }

        await OpenEntryAsync(id);
        if (viewModel.SelectedEntryId == id)
        {
            WorkspaceTabs.SelectedIndex = 0;
        }
    }

    private async void WorkspaceTabs_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!IsWorkspaceSelectionChange(e))
        {
            return;
        }

        if (ShouldConfirmCharacterExit())
        {
            var requestedWorkspace = WorkspaceTabs.SelectedIndex;
            WorkspaceTabs.SelectedIndex = 1;
            if (await ConfirmCharacterExitAsync())
            {
                WorkspaceTabs.SelectedIndex = requestedWorkspace;
            }

            return;
        }

        workspaceSidebar.PreserveWidthOnTabChange(this, EntrySidebar.Bounds.Width);
        activeWorkspaceIndex = WorkspaceTabs.SelectedIndex;
        if (ShouldRefreshCharacterReferences(e))
        {
            await RunCharacterOperationAsync(ct => viewModel.Characters.RefreshReferencesAsync(ct));
        }
    }

    private async void SearchResults_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not ListBox { SelectedItem: EntrySearchItem item })
        {
            return;
        }

        if (CanEditEntry())
        {
            await OpenEntryAsync(item.Id);
            if (viewModel.SelectedEntryId != item.Id)
            {
                SearchResultsList.SelectedItem = viewModel.SearchResults.FirstOrDefault(result => result.Id == viewModel.SelectedEntryId);
            }
        }
    }

    private async void EntryTree_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (treeSelection.IsSynchronizing)
        {
            return;
        }

        if (sender is not TreeView { SelectedItem: EntryTreeNodeViewModel node })
        {
            return;
        }

        if (node.EntryId is not { } entryId)
        {
            treeSelection.Accept(node);
            viewModel.SelectCreationContext(node.CreationContext);
            return;
        }

        if (!viewModel.EntryEditor.IsEditingEnabled)
        {
            return;
        }

        var previousNode = treeSelection.Current;
        try
        {
            var navigated = false;
            await windowOperationLifetime.TrackAsync(
                ct => uiOperationGuard.RunAsync(
                    async innerCt =>
                    {
                        navigated = await editorNavigationService.NavigateToAsync(
                            entryId,
                            navigationContext,
                            innerCt);
                    },
                    cancellationToken: ct));

            if (!navigated && !IsShuttingDown())
            {
                treeSelection.Select(previousNode);
            }
            else if (navigated)
            {
                treeSelection.Accept(node);
            }
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private void EntryEditor_ProseHelpRequested(object? sender, EventArgs e) => dialogService.ShowProseHelp(this);

    private async void EntryEditor_TargetPickerRequested(object? sender, ChoiceDraftEventArgs e)
    {
        if (!CanEditEntry())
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
                        var result = await dialogService.SelectTargetAsync(this, picker, innerCt);
                        if (result is not { } selection)
                        {
                            return;
                        }

                        if (selection.Action == TargetSelectionAction.CreatePlaceholder)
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
                    cancellationToken: ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async void EntryEditor_TargetOpenRequested(EntryId targetId) => await OpenEntryAsync(targetId);

    private async Task OpenEntryAsync(EntryId targetId)
    {
        if (!CanEditEntry())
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
                            navigationContext,
                            innerCt);
                    },
                    cancellationToken: ct));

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
        Func<EditorNavigationContext, CancellationToken, Task<bool>> navigateAsync)
    {
        if (!CanEditEntry())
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
                            navigationContext,
                            innerCt);
                    },
                    cancellationToken: ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }
    }

    private async Task<bool> LoadEntryAsync(EntryId id, CancellationToken cancellationToken = default)
    {
        var selected = await viewModel.SelectEntryAsync(id, cancellationToken);
        if (selected)
        {
            SynchronizeTreeSelection();
        }

        return selected;
    }

    private Task<bool> CreateNewEntryAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        viewModel.NewEntry();
        return Task.FromResult(true);
    }

    private async Task<bool> ReloadEntriesAsync(CancellationToken cancellationToken = default)
    {
        await viewModel.RefreshAsync(cancellationToken);
        await viewModel.Characters.RefreshAsync(cancellationToken);
        SynchronizeTreeSelection();
        return true;
    }

    private Task<bool> PrepareDeleteAsync(CancellationToken cancellationToken = default) =>
        editorNavigationService.ReloadAsync(
            reloadCt => viewModel.EntryEditor.CurrentEntryId is { } currentEntryId
                ? LoadEntryAsync(currentEntryId, reloadCt)
                : Task.FromResult(false),
            navigationContext,
            cancellationToken);

    private async Task<EntryId?> CompleteDeletionAsync(CancellationToken cancellationToken = default)
    {
        await viewModel.RefreshAsync(cancellationToken);
        SynchronizeTreeSelection();
        return null;
    }

    private Task<EntryId?> HandleDeletionFailureAsync(
        EditorErrorBase error,
        CancellationToken cancellationToken = default) =>
        error switch
        {
            EntryHasInboundReferences blocked => dialogService.ShowInboundReferencesAsync(
                this,
                blocked,
                cancellationToken),
            _ => ShowDeleteErrorAsync(cancellationToken),
        };

    private async Task<EntryId?> ShowDeleteErrorAsync(CancellationToken cancellationToken = default)
    {
        await dialogService.ShowErrorAsync(viewModel.EntryEditor.ErrorMessage, cancellationToken);
        return null;
    }

    private void SynchronizeTreeSelection() => treeSelection.Synchronize(viewModel.Acts, viewModel.SelectedEntryId);

    private bool IsShuttingDown() => windowOperationLifetime.IsShutdownRequested;

    private bool CanEditEntry() => !IsShuttingDown() && viewModel.EntryEditor.IsEditingEnabled;

    private bool CanDeleteEntry() => CanEditEntry() && viewModel.EntryEditor.IsExistingEntry;

    private bool IsWorkspaceSelectionChange(SelectionChangedEventArgs e) => viewModel is not null && ReferenceEquals(e.Source, WorkspaceTabs);

    private bool ShouldConfirmCharacterExit() => activeWorkspaceIndex == 1 && WorkspaceTabs.SelectedIndex != 1 && viewModel.Characters.HasPendingColour;

    private async Task<bool> ConfirmCharacterExitAsync()
    {
        var allowed = false;
        try
        {
            await windowOperationLifetime.TrackAsync(ct => uiOperationGuard.RunAsync(async innerCt => allowed = await viewModel.Characters.EnsurePendingColourAsync(this, innerCt), cancellationToken: ct));
        }
        catch (OperationCanceledException) when (IsShuttingDown())
        {
        }

        return allowed;
    }

    private async Task<bool> AuthorizeDatabaseReplacementAsync(CancellationToken cancellationToken = default)
    {
        if (!await viewModel.Characters.ConfirmPendingColourForDatabaseReplacementAsync(this, cancellationToken))
        {
            return false;
        }

        return await databaseReplacementCloseAuthorization.AuthorizeAsync(cancellationToken);
    }

    private EditorWorkspace CurrentWorkspace() => WorkspaceTabs.SelectedIndex == 0 ? EditorWorkspace.Entries : EditorWorkspace.Characters;

    private SaveAvailability CurrentSaveAvailability() => viewModel.CanSave ? SaveAvailability.Available : SaveAvailability.Unavailable;

    private bool ShouldRefreshCharacterReferences(SelectionChangedEventArgs e) =>
        viewModel is not null
        && ReferenceEquals(e.Source, WorkspaceTabs)
        && WorkspaceTabs.SelectedIndex == 1
        && viewModel.Characters.IsReferenceIndexStale;

    private void ExecuteShortcut(EditorShortcut shortcut, RoutedEventArgs e)
    {
        switch (shortcut)
        {
            case EditorShortcut.OpenBook:
                OpenDatabaseButton_Click(this, e);
                break;
            case EditorShortcut.NewEntry:
                NewButton_Click(this, e);
                break;
            case EditorShortcut.SaveEntry:
                _ = SaveEntryAsync();
                break;
            case EditorShortcut.GoBack:
                _ = NavigateHistoryAsync(editorNavigationService.GoBackAsync);
                break;
            case EditorShortcut.GoForward:
                _ = NavigateHistoryAsync(editorNavigationService.GoForwardAsync);
                break;
            case EditorShortcut.NewCharacter:
                CharactersPage.FocusNewCharacterName();
                break;
            case EditorShortcut.PreviousCharacter:
                _ = CharactersPage.GoBackAsync();
                break;
            case EditorShortcut.NextCharacter:
                _ = CharactersPage.GoForwardAsync();
                break;
        }
    }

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
                        if (await viewModel.Characters.EnsurePendingColourAsync(this, innerCt))
                        {
                            canClose = await editorNavigationService.CanCloseAsync(
                                navigationContext,
                                innerCt);
                        }
                    },
                    cancellationToken: ct));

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
