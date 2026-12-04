namespace Gamebook.Application.Authoring.Entries.ValidationIssues;

public sealed record BlankEntryMetadata(string FieldName)
    : EntryValidationIssueBase("blank-entry-metadata", $"{FieldName} is required.");
