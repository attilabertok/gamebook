namespace Gamebook.Application.Authoring;

public sealed record BlankEntryMetadata(string FieldName)
    : EntryValidationIssue("blank-entry-metadata", $"{FieldName} is required.");
