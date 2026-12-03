namespace Gamebook.Application.Authoring.Entries.ValidationIssues;

public sealed record BlankChoiceText(int ChoiceIndex)
    : EntryValidationIssue("blank-choice-text", $"Choice {ChoiceIndex + 1} text is required.");
