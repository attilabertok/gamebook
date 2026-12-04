using System.Collections.Immutable;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Entries.ValidationIssues;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Editor.Entries;

public sealed record EditorFieldError(string FieldKey, string Message, Option<int> ChoiceIndex)
{
    public static ImmutableArray<EditorFieldError> From(EditorErrorBase error) => error switch
    {
        InvalidEntryDraft draft => [.. draft.Issues.SelectMany(issue => MapIssue(issue))],
        EntryAlreadyExists => [new("Code", "This entry already exists. Choose another code or location.", Option<int>.None())],
        _ => [],
    };

    private static ImmutableArray<EditorFieldError> MapIssue(EntryValidationIssueBase issue) => issue switch
    {
        BlankEntryMetadata metadata => [new(metadata.FieldName, metadata.Message, Option<int>.None())],
        BlankChoiceText choice => [new("Text", choice.Message, Option<int>.Some(choice.ChoiceIndex))],
        MissingChoiceTarget choice => [new("Target", choice.Message, Option<int>.Some(choice.ChoiceIndex))],
        _ => [],
    };
}
