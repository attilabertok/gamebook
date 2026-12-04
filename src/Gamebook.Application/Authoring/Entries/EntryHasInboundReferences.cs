using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Authoring.Errors.Guards;
using Gamebook.Domain.Entries;

namespace Gamebook.Application.Authoring.Entries;

public sealed record EntryHasInboundReferences : EditorErrorBase
{
    public EntryHasInboundReferences(EntryId id, ImmutableArray<EntryReference> references)
    {
        Id = id;
        References = references;
    }

    public EntryId Id
    {
        get;
        init
        {
            EditorErrorGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }

    public ImmutableArray<EntryReference> References
    {
        get;
        init
        {
            EditorErrorGuards.ValidateItems(value, nameof(value));
            field = value;
        }
    }
}
