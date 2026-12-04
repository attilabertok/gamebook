using Gamebook.Application.Authoring.Entries.ValidationIssues;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Authoring.Errors.Guards;

namespace Gamebook.Application.Authoring.Entries;

public sealed record InvalidEntryDraft : EditorErrorBase
{
    public InvalidEntryDraft(ImmutableArray<EntryValidationIssueBase> issues)
    {
        Issues = issues;
    }

    public ImmutableArray<EntryValidationIssueBase> Issues
    {
        get;
        init
        {
            EditorErrorGuards.ValidateItems(value, nameof(value));
            field = value;
        }
    }
}
