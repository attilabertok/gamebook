namespace Gamebook.Application.Authoring;

public sealed record MissingChoiceTarget(int ChoiceIndex)
    : EntryValidationIssue("missing-choice-target", $"Choice {ChoiceIndex + 1} target is required.");
