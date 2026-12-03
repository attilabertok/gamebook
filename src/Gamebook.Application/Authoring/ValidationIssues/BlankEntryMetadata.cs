namespace Gamebook.Application.Authoring.ValidationIssues;

public sealed record BlankEntryMetadata(string FieldName)
    : EntryValidationIssue("blank-entry-metadata", $"{FieldName} is required.");
