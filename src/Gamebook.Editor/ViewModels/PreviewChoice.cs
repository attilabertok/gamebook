using Gamebook.Domain.Entries;

namespace Gamebook.Editor.ViewModels;

public sealed record PreviewChoice(string Text, EntryId? Target);
