using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

internal static class EditorTestSupport
{
    public static CharactersViewModel CreateCharacters(EntryEditorViewModel editor, IDialogService? dialogs = null) =>
        new(editor.AuthoringService, dialogs ?? new CharactersViewModelTests.RecordingDialogService());
}
