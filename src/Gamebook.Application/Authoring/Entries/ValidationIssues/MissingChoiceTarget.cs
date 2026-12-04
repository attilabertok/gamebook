namespace Gamebook.Application.Authoring.Entries.ValidationIssues;

public sealed record MissingChoiceTarget(int ChoiceIndex)
    : EntryValidationIssueBase("missing-choice-target", $"Choice {ChoiceIndex + 1} target is required.");
