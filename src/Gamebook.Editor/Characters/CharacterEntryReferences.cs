using Gamebook.Domain.Entries;

namespace Gamebook.Editor.Characters;

public sealed record CharacterEntryReferences(EntryId EntryId, string Kinds, string Excerpt)
{
    public string Code => EntryId.Code.Value;
}
