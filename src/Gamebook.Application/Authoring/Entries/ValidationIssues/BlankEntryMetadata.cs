namespace Gamebook.Application.Authoring.Entries.ValidationIssues;

public sealed record BlankEntryMetadata(string FieldName)
    : EntryValidationIssue("blank-entry-metadata", $"{FieldName} is required.");
