using Gamebook.Domain.Entries;

namespace Gamebook.Editor.Views;

public sealed record TargetPickerDialogResult(
    EntryId EntryId,
    TargetSelectionAction Action);
