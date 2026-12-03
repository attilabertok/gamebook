using Gamebook.Domain.Entries;

namespace Gamebook.Editor.TargetSelection;

public sealed record TargetPickerDialogResult(
    EntryId EntryId,
    TargetSelectionAction Action);
