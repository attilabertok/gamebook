using Gamebook.Domain.Ids;

namespace Gamebook.Editor.ViewModels;

public sealed record TargetPickerOption(EntryId EntryId, string DisplayText, string Excerpt = "", string SearchContent = "");
