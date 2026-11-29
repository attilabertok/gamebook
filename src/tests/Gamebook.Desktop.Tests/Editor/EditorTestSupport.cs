using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

internal static class EditorTestSupport
{
    public static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));

    public static Entry CreateEntry(string code, string prose) =>
        new(CreateEntryId("Act A", "Chapter 1", "Scene East", code), [new Paragraph(prose)], []);

    public static CharactersViewModel CreateCharacters(EntryEditorViewModel editor, IDialogService? dialogs = null) =>
        new(editor.AuthoringService, dialogs ?? new CharactersViewModelTests.RecordingDialogService());
}
