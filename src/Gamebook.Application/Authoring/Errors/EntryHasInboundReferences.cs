using Gamebook.Application.Authoring.Errors.Guards;
using Gamebook.Domain.Ids;

namespace Gamebook.Application.Authoring.Errors;

public sealed record EntryHasInboundReferences : EditorError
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
            EditorErrorGuards.ValidateReferences(value, nameof(value));
            field = value;
        }
    }
}
