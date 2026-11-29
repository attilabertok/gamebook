using Gamebook.Domain.Ids;

namespace Gamebook.Editor.Views;

public sealed record TargetPickerDialogResult(
    EntryId EntryId,
    TargetSelectionAction Action);
