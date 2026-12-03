using Gamebook.Domain.Entries;

namespace Gamebook.Editor.Preview;

public sealed record PreviewChoice(string Text, EntryId? Target);
