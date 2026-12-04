using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Authoring.Errors.Guards;
using Gamebook.Domain.Entries;

namespace Gamebook.Application.Authoring.Entries;

public sealed record EntryIsConfiguredStart : EditorErrorBase
{
    public EntryIsConfiguredStart(EntryId id)
    {
        Id = id;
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
}
