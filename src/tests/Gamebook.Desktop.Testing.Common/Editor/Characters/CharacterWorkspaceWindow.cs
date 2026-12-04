using Avalonia.Controls;
using Gamebook.Desktop.Testing.Common.Editor.Dialogs;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Workspace;
using IEditorWindowOperationLifetime = Gamebook.UI.Windowing.IWindowOperationLifetime;

namespace Gamebook.Desktop.Testing.Common.Editor.Characters;

internal static class CharacterWorkspaceWindow
{
    public static MainWindow CreateWindow(FakeGamebookStore store)
    {
        var editor = EditorTestSupport.CreateEditor(store);
        var characters = EditorTestSupport.CreateCharacters(editor);
        var viewModel = new MainWindowViewModel(store, editor, characters);
        var dialogs = new RecordingDialogService();
        var confirmation = new NoopDraftConfirmationService();
        return new MainWindow(
            viewModel,
            dialogs,
            new UiOperationGuard(dialogs),
            new ImmediateWindowOperationLifetime(),
            EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
            confirmation,
            new EditorNavigationService(editor, confirmation));
    }

    private sealed class NoopDraftConfirmationService : IEditorDraftConfirmationService
    {
        public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(UnsavedChangesDecision.Discard);
    }

    private sealed class ImmediateWindowOperationLifetime : IEditorWindowOperationLifetime
    {
        public CancellationToken OperationCancellationToken => CancellationToken.None;

        public bool IsShutdownRequested => false;

        public Task TrackAsync(Func<CancellationToken, Task> operation) => operation(CancellationToken.None);

        public Task ShutdownAsync() => Task.CompletedTask;
    }
}
