namespace Gamebook.Application.Authoring;

public sealed record BlankChoiceText(int ChoiceIndex)
    : EntryValidationIssue("blank-choice-text", $"Choice {ChoiceIndex + 1} text is required.");
