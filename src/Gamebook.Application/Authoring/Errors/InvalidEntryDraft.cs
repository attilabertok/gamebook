using Gamebook.Application.Authoring.Errors.Guards;
using Gamebook.Application.Authoring.ValidationIssues;

namespace Gamebook.Application.Authoring.Errors;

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
            EditorErrorGuards.ValidateIssues(value, nameof(value));
            field = value;
        }
    }
}
