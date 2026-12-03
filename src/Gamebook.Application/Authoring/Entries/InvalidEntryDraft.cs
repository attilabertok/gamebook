using Gamebook.Application.Authoring.Entries.ValidationIssues;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Authoring.Errors.Guards;

namespace Gamebook.Application.Authoring.Entries;

public sealed record InvalidEntryDraft : EditorError
{
    public InvalidEntryDraft(ImmutableArray<EntryValidationIssue> issues)
    {
        Issues = issues;
    }

    public ImmutableArray<EntryValidationIssue> Issues
    {
        get;
        init
        {
            EditorErrorGuards.ValidateItems(value, nameof(value));
            field = value;
        }
    }
}
