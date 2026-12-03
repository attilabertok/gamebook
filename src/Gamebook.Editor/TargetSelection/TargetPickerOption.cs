using Gamebook.Domain.Entries;

namespace Gamebook.Editor.TargetSelection;

public sealed record TargetPickerOption(EntryId EntryId, string DisplayText, string Excerpt = "", string SearchContent = "");
