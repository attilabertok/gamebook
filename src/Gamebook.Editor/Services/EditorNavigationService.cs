using Gamebook.Domain;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Services;

public sealed class EditorNavigationService(EntryEditorViewModel entryEditor)
{
    private readonly EntryEditorViewModel _entryEditor =
        entryEditor ?? throw new ArgumentNullException(nameof(entryEditor));

    public Task LoadEntryAsync(EntryId id, CancellationToken ct) =>
        _entryEditor.LoadAsync(id, ct);

    public void CreateNewEntry() => _entryEditor.NewEntry();
}
