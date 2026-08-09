using System.Collections.Immutable;
using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public static class EntryValidation
{
    public static Result<Entry, EditorError> ValidateAndBuild(SaveEntryCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var issues = ImmutableArray.CreateBuilder<EntryValidationIssue>();

        AddBlankMetadataIssueIfNeeded(command.Act, nameof(command.Act), issues);
        AddBlankMetadataIssueIfNeeded(command.Chapter, nameof(command.Chapter), issues);
        AddBlankMetadataIssueIfNeeded(command.Scene, nameof(command.Scene), issues);
        AddBlankMetadataIssueIfNeeded(command.Code, nameof(command.Code), issues);

        for (var index = 0; index < command.Choices.Length; index++)
        {
            var choice = command.Choices[index];

            if (string.IsNullOrWhiteSpace(choice.Text))
            {
                issues.Add(new BlankChoiceText(index));
            }

            if (!HasInitializedEntryId(choice.Target))
            {
                issues.Add(new MissingChoiceTarget(index));
            }
        }

        if (issues.Count > 0)
        {
            return Result<Entry, EditorError>.Failure(new InvalidEntryDraft(issues.ToImmutable()));
        }

        var entry = new Entry(
            new EntryId(
                new ActId(command.Act),
                new ChapterId(command.Chapter),
                new SceneId(command.Scene),
                new EntryCode(command.Code)),
            EntryDraftParser.ParseParagraphs(command.Text),
            command.Choices
                .Select(choice => new Choice(choice.Text, choice.Target!.Value))
                .ToImmutableArray());

        return Result<Entry, EditorError>.Success(entry);
    }

    private static void AddBlankMetadataIssueIfNeeded(
        string value,
        string fieldName,
        ImmutableArray<EntryValidationIssue>.Builder issues)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            issues.Add(new BlankEntryMetadata(fieldName));
        }
    }

    private static bool HasInitializedEntryId(EntryId? target)
    {
        if (target is null)
        {
            return false;
        }

        try
        {
            _ = target.Value.Act;
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}

public abstract record EntryValidationIssue(string Code, string Message);

public sealed record BlankEntryMetadata(string FieldName)
    : EntryValidationIssue("blank-entry-metadata", $"{FieldName} is required.");

public sealed record BlankChoiceText(int ChoiceIndex)
    : EntryValidationIssue("blank-choice-text", $"Choice {ChoiceIndex + 1} text is required.");

public sealed record MissingChoiceTarget(int ChoiceIndex)
    : EntryValidationIssue("missing-choice-target", $"Choice {ChoiceIndex + 1} target is required.");
