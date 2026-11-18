using Gamebook.Domain.Ids;

namespace Gamebook.Editor.ViewModels;

public sealed record PreviewChoice(string Text, EntryId? Target);
