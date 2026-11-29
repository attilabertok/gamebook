using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Xunit.Sdk;
using static Gamebook.Application.Tests.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Authoring;

public sealed class EntryValidationTests
{
    public static TheoryData<SaveEntryCommand, string> BlankMetadataCommands =>
        new()
        {
            { CreateCommand(act: " "), "Act" },
            { CreateCommand(chapter: "\t"), "Chapter" },
            { CreateCommand(scene: "  "), "Scene" },
            { CreateCommand(code: " "), "Code" },
        };

    [Fact]
    public void ValidateAndBuild_ValidDraft_BecomesImmutableEntry()
    {
        var command = CreateCommand(
            code: "4A",
            text: "Atlas looked up from the papers.\n\n\"Tee Cee sent you, didn't he?\"",
            choices: [new SaveChoiceCommand("Ask about the papers", CreateEntryId("4B"))]);

        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(command));

        entry.Id.Act.Value.Should().Be("1");
        entry.Id.Chapter.Value.Should().Be("2");
        entry.Id.Scene.Value.Should().Be("3");
        entry.Id.Code.Value.Should().Be("4A");
        entry.Paragraphs.Select(paragraph => paragraph.Text).ToArray().Should().Equal(["Atlas looked up from the papers.", "\"Tee Cee sent you, didn't he?\""]);
        entry.Choices.Select(choice => choice.Text).ToArray().Should().Equal(["Ask about the papers"]);
        entry.Choices.Select(choice => choice.Target.Code.Value).ToArray().Should().Equal(["4B"]);
    }

    [Theory]
    [MemberData(nameof(BlankMetadataCommands))]
    public void ValidateAndBuild_BlankMetadata_FailsValidation(SaveEntryCommand command, string fieldName)
    {
        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        var issue = error.Issues.Should().ContainSingle().Which;
        var metadataIssue = issue.Should().BeOfType<BlankEntryMetadata>().Which;
        metadataIssue.FieldName.Should().Be(fieldName);
    }

    [Fact]
    public void ValidateAndBuild_accumulates_metadata_and_choice_errors_on_an_incomplete_draft()
    {
        var identity = new EntryDraftIdentity(string.Empty, " ", string.Empty, " ");
        var command = new SaveEntryCommand(identity, string.Empty, [new SaveChoiceCommand(string.Empty, null)]);

        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        error.Issues.Should().Equal(
            new BlankEntryMetadata(nameof(EntryDraftIdentity.Act)),
            new BlankEntryMetadata(nameof(EntryDraftIdentity.Chapter)),
            new BlankEntryMetadata(nameof(EntryDraftIdentity.Scene)),
            new BlankEntryMetadata(nameof(EntryDraftIdentity.Code)),
            new BlankChoiceText(0),
            new MissingChoiceTarget(0));
    }

    [Fact]
    public void ValidateAndBuild_BlankChoiceText_FailsValidation()
    {
        var command = CreateCommand(
            choices: [new SaveChoiceCommand(" \t ", CreateEntryId("4B"))]);

        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        var issue = error.Issues.Should().ContainSingle().Which;
        var choiceTextIssue = issue.Should().BeOfType<BlankChoiceText>().Which;
        choiceTextIssue.ChoiceIndex.Should().Be(0);
    }

    [Fact]
    public void ValidateAndBuild_MissingTarget_FailsValidation()
    {
        var command = CreateCommand(
            choices: [new SaveChoiceCommand("Open the trapdoor", null)]);

        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        var issue = error.Issues.Should().ContainSingle().Which;
        var targetIssue = issue.Should().BeOfType<MissingChoiceTarget>().Which;
        targetIssue.ChoiceIndex.Should().Be(0);
    }

    [Fact]
    public void ValidateAndBuild_DefaultTargetValue_FailsValidation()
    {
        var command = CreateCommand(
            choices: [new SaveChoiceCommand("Open the trapdoor", default(EntryId))]);

        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        var issue = error.Issues.Should().ContainSingle().Which;
        var targetIssue = issue.Should().BeOfType<MissingChoiceTarget>().Which;
        targetIssue.ChoiceIndex.Should().Be(0);
    }

    [Fact]
    public void ValidateAndBuild_AllowsZeroChoices()
    {
        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(CreateCommand()));

        entry.Choices.Should().BeEmpty();
    }

    [Fact]
    public void ValidateAndBuild_AllowsZeroParagraphsForPlaceholders()
    {
        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(CreateCommand(text: string.Empty)));

        entry.Paragraphs.Should().BeEmpty();
        entry.Choices.Should().BeEmpty();
    }

    [Fact]
    public void ValidateAndBuild_SelfTarget_IsAllowed()
    {
        var command = CreateCommand(
            code: "4A",
            choices: [new SaveChoiceCommand("Wait here", CreateEntryId("4A"))]);

        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(command));

        entry.Choices[0].Target.Should().Be(entry.Id);
    }

    [Fact]
    public void ValidateAndBuild_PreservesChoiceOrder()
    {
        var command = CreateCommand(
            choices:
            [
                new SaveChoiceCommand("First", CreateEntryId("4B")),
                new SaveChoiceCommand("Second", CreateEntryId("4C")),
                new SaveChoiceCommand("Third", CreateEntryId("4D")),
            ]);

        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(command));

        entry.Choices.Select(choice => choice.Text).ToArray().Should().Equal(["First", "Second", "Third"]);
        entry.Choices.Select(choice => choice.Target.Code.Value).ToArray().Should().Equal(["4B", "4C", "4D"]);
    }

    private static Entry AssertSuccess(Result<Entry, EditorError> result) =>
        result.Match(
            onSuccess: static entry => entry,
            onFailure: error => throw new XunitException($"Expected success but got {error}."));

    private static InvalidEntryDraft AssertFailure(Result<Entry, EditorError> result) =>
        result.Match(
            onSuccess: static _ => throw new XunitException("Expected validation failure."),
            onFailure: error => error.Should().BeOfType<InvalidEntryDraft>().Which);
}
