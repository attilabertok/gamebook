using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Desktop.Testing.Common.Editor.Dialogs;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Characters;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Entries;

namespace Gamebook.Desktop.Testing.Common.Editor;

internal static class EditorTestSupport
{
    public static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));

    public static Entry CreateEntry(string code, string prose) =>
        new(CreateEntryId("Act A", "Chapter 1", "Scene East", code), [new Paragraph(prose)], []);

    public static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    public static CharactersViewModel CreateCharacters(EntryEditorViewModel editor, IDialogService? dialogs = null) =>
        new(editor.AuthoringService, dialogs ?? new RecordingDialogService());

    public static EditorErrorBase AssertFailure<T>(Result<T, EditorErrorBase> result) =>
        result.Match(
            onSuccess: static _ => throw new Xunit.Sdk.XunitException("Expected failure."),
            onFailure: static error => error);
}
