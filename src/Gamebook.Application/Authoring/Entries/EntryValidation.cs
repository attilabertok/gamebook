using Gamebook.Application.Authoring.Entries.ValidationIssues;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring.Entries;

public static class EntryValidation
{
    public static Result<Entry, EditorErrorBase> ValidateAndBuild(SaveEntryCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        var issues = ImmutableArray.CreateBuilder<EntryValidationIssueBase>();

        AddBlankMetadataIssueIfNeeded(command.Identity.Act, nameof(command.Identity.Act), issues);
        AddBlankMetadataIssueIfNeeded(command.Identity.Chapter, nameof(command.Identity.Chapter), issues);
        AddBlankMetadataIssueIfNeeded(command.Identity.Scene, nameof(command.Identity.Scene), issues);
        AddBlankMetadataIssueIfNeeded(command.Identity.Code, nameof(command.Identity.Code), issues);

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
            return Result<Entry, EditorErrorBase>.Failure(new InvalidEntryDraft(issues.ToImmutable()));
        }

        var paragraphs = command.Paragraphs is { } storedParagraphs &&
            string.Equals(
                EntryDraftParser.FormatParagraphs(storedParagraphs),
                command.Text,
                StringComparison.Ordinal)
                ? storedParagraphs
                : EntryDraftParser.ParseParagraphs(command.Text);
        var entry = new Entry(
            new EntryId(
                new ActId(command.Identity.Act),
                new ChapterId(command.Identity.Chapter),
                new SceneId(command.Identity.Scene),
                new EntryCode(command.Identity.Code)),
            paragraphs,
            [
                .. command.Choices
                    .Select(choice => new Choice(choice.Text, choice.Target!.Value))
            ]);

        return Result<Entry, EditorErrorBase>.Success(entry);
    }

    private static void AddBlankMetadataIssueIfNeeded(
        string value,
        string fieldName,
        ImmutableArray<EntryValidationIssueBase>.Builder issues)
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
