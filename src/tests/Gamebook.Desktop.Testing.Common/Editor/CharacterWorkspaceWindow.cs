using Avalonia.Controls;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using IEditorWindowOperationLifetime = Gamebook.UI.IWindowOperationLifetime;

namespace Gamebook.Desktop.Testing.Common.Editor;

internal static class CharacterWorkspaceWindow
{
    public static Gamebook.Editor.MainWindow CreateWindow(FakeGamebookStore store)
    {
        var editor = EditorTestSupport.CreateEditor(store);
        var characters = EditorTestSupport.CreateCharacters(editor);
        var viewModel = new MainWindowViewModel(store, editor, characters);
        var dialogs = new RecordingDialogService();
        var confirmation = new NoopDraftConfirmationService();
        return new Gamebook.Editor.MainWindow(
            viewModel,
            dialogs,
            new Gamebook.Editor.UiOperationGuard(dialogs),
            new ImmediateWindowOperationLifetime(),
            Gamebook.Editor.EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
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
