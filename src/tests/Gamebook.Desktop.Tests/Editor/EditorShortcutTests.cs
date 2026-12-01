using Avalonia.Input;
using FluentAssertions;
using Gamebook.Editor.Services;

namespace Gamebook.Desktop.Tests.Editor;

[Trait("Category", "Unit")]
public sealed class EditorShortcutTests
{
    [Theory]
    [InlineData(Key.S, KeyModifiers.Control, EditorWorkspace.Entries, SaveAvailability.Available, true)]
    [InlineData(Key.S, KeyModifiers.Control, EditorWorkspace.Characters, SaveAvailability.Available, false)]
    [InlineData(Key.S, KeyModifiers.Control, EditorWorkspace.Entries, SaveAvailability.Unavailable, false)]
    [InlineData(Key.N, KeyModifiers.Control, EditorWorkspace.Characters, SaveAvailability.Available, true)]
    [InlineData(Key.Left, KeyModifiers.Alt, EditorWorkspace.Characters, SaveAvailability.Unavailable, true)]
    [InlineData(Key.Right, KeyModifiers.Alt, EditorWorkspace.Characters, SaveAvailability.Unavailable, true)]
    [InlineData(Key.O, KeyModifiers.Control, EditorWorkspace.Characters, SaveAvailability.Unavailable, true)]
    [InlineData(Key.Delete, KeyModifiers.None, EditorWorkspace.Entries, SaveAvailability.Available, false)]
    public void Shortcuts_respect_workspace_and_save_availability(Key key, KeyModifiers modifiers, EditorWorkspace workspace, SaveAvailability saveAvailability, bool expected)
    {
        EditorShortcuts.Resolve(key, modifiers, workspace, saveAvailability).Match(_ => true, () => false).Should().Be(expected);
    }
}
