using Avalonia.Input;
using Gamebook.Domain.Foundation;

namespace Gamebook.Editor.Services;

public static class EditorShortcuts
{
    public static Option<EditorShortcut> Resolve(Key key, KeyModifiers modifiers, EditorWorkspace workspace, SaveAvailability saveAvailability) =>
        (Key: key, Modifiers: modifiers, Workspace: workspace, SaveAvailability: saveAvailability) switch
        {
            (Key.O, KeyModifiers.Control, _, _) => Option<EditorShortcut>.Some(EditorShortcut.OpenBook),
            (Key.N, KeyModifiers.Control, EditorWorkspace.Entries, _) => Option<EditorShortcut>.Some(EditorShortcut.NewEntry),
            (Key.S, KeyModifiers.Control, EditorWorkspace.Entries, SaveAvailability.Available) => Option<EditorShortcut>.Some(EditorShortcut.SaveEntry),
            (Key.Left, KeyModifiers.Alt, EditorWorkspace.Entries, _) => Option<EditorShortcut>.Some(EditorShortcut.GoBack),
            (Key.Right, KeyModifiers.Alt, EditorWorkspace.Entries, _) => Option<EditorShortcut>.Some(EditorShortcut.GoForward),
            _ => Option<EditorShortcut>.None(),
        };
}
