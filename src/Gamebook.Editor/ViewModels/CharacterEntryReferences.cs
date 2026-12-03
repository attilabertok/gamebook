using Gamebook.Domain.Entries;

namespace Gamebook.Editor.ViewModels;

public sealed record CharacterEntryReferences(EntryId EntryId, string Kinds, string Excerpt)
{
    public string Code => EntryId.Code.Value;
}
