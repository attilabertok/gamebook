using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Xunit.Sdk;

namespace Gamebook.Application.Tests.Authoring;

public sealed class EntryValidationTests
{
    public static TheoryData<SaveEntryCommand, string> BlankMetadataCommands =>
        new()
        {
            { CreateValidCommand(act: " "), "Act" },
            { CreateValidCommand(chapter: "\t"), "Chapter" },
            { CreateValidCommand(scene: "  "), "Scene" },
            { CreateValidCommand(code: " "), "Code" },
        };

    [Fact]
    public void ValidateAndBuild_ValidDraft_BecomesImmutableEntry()
    {
        var command = CreateValidCommand(
            code: "4A",
            text: "Atlas looked up from the papers.\n\n\"Tee Cee sent you, didn't he?\"",
            choices: [new SaveChoiceCommand("Ask about the papers", CreateEntryId("4B"))]);

        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(command));

        Assert.Equal("1", entry.Id.Act.Value);
        Assert.Equal("2", entry.Id.Chapter.Value);
        Assert.Equal("3", entry.Id.Scene.Value);
        Assert.Equal("4A", entry.Id.Code.Value);
        Assert.Equal(
            ["Atlas looked up from the papers.", "\"Tee Cee sent you, didn't he?\""],
            entry.Paragraphs.Select(paragraph => paragraph.Text).ToArray());
        Assert.Equal(["Ask about the papers"], entry.Choices.Select(choice => choice.Text).ToArray());
        Assert.Equal(["4B"], entry.Choices.Select(choice => choice.Target.Code.Value).ToArray());
    }

    [Theory]
    [MemberData(nameof(BlankMetadataCommands))]
    public void ValidateAndBuild_BlankMetadata_FailsValidation(SaveEntryCommand command, string fieldName)
    {
        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        var issue = Assert.Single(error.Issues);
        var metadataIssue = Assert.IsType<BlankEntryMetadata>(issue);
        Assert.Equal(fieldName, metadataIssue.FieldName);
    }

    [Fact]
    public void ValidateAndBuild_BlankChoiceText_FailsValidation()
    {
        var command = CreateValidCommand(
            choices: [new SaveChoiceCommand(" \t ", CreateEntryId("4B"))]);

        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        var issue = Assert.Single(error.Issues);
        var choiceTextIssue = Assert.IsType<BlankChoiceText>(issue);
        Assert.Equal(0, choiceTextIssue.ChoiceIndex);
    }

    [Fact]
    public void ValidateAndBuild_MissingTarget_FailsValidation()
    {
        var command = CreateValidCommand(
            choices: [new SaveChoiceCommand("Open the trapdoor", null)]);

        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        var issue = Assert.Single(error.Issues);
        var targetIssue = Assert.IsType<MissingChoiceTarget>(issue);
        Assert.Equal(0, targetIssue.ChoiceIndex);
    }

    [Fact]
    public void ValidateAndBuild_DefaultTargetValue_FailsValidation()
    {
        var command = CreateValidCommand(
            choices: [new SaveChoiceCommand("Open the trapdoor", default(EntryId))]);

        var error = AssertFailure(EntryValidation.ValidateAndBuild(command));

        var issue = Assert.Single(error.Issues);
        var targetIssue = Assert.IsType<MissingChoiceTarget>(issue);
        Assert.Equal(0, targetIssue.ChoiceIndex);
    }

    [Fact]
    public void ValidateAndBuild_AllowsZeroChoices()
    {
        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(CreateValidCommand()));

        Assert.Empty(entry.Choices);
    }

    [Fact]
    public void ValidateAndBuild_AllowsZeroParagraphsForPlaceholders()
    {
        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(CreateValidCommand(text: "")));

        Assert.Empty(entry.Paragraphs);
        Assert.Empty(entry.Choices);
    }

    [Fact]
    public void ValidateAndBuild_SelfTarget_IsAllowed()
    {
        var command = CreateValidCommand(
            code: "4A",
            choices: [new SaveChoiceCommand("Wait here", CreateEntryId("4A"))]);

        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(command));

        Assert.Equal(entry.Id, entry.Choices[0].Target);
    }

    [Fact]
    public void ValidateAndBuild_PreservesChoiceOrder()
    {
        var command = CreateValidCommand(
            choices:
            [
                new SaveChoiceCommand("First", CreateEntryId("4B")),
                new SaveChoiceCommand("Second", CreateEntryId("4C")),
                new SaveChoiceCommand("Third", CreateEntryId("4D")),
            ]);

        var entry = AssertSuccess(EntryValidation.ValidateAndBuild(command));

        Assert.Equal(["First", "Second", "Third"], entry.Choices.Select(choice => choice.Text).ToArray());
        Assert.Equal(["4B", "4C", "4D"], entry.Choices.Select(choice => choice.Target.Code.Value).ToArray());
    }

    private static SaveEntryCommand CreateValidCommand(
        string act = "1",
        string chapter = "2",
        string scene = "3",
        string code = "4A",
        string text = "A quiet room.",
        params SaveChoiceCommand[] choices) =>
        new(
            act,
            chapter,
            scene,
            code,
            text,
            choices.ToImmutableArray());

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode(code));

    private static Entry AssertSuccess(Result<Entry, EditorError> result) =>
        result.Match(
            onSuccess: static entry => entry,
            onFailure: error => throw new XunitException($"Expected success but got {error}."));

    private static InvalidEntryDraft AssertFailure(Result<Entry, EditorError> result) =>
        result.Match(
            onSuccess: static _ => throw new XunitException("Expected validation failure."),
            onFailure: error => Assert.IsType<InvalidEntryDraft>(error));
}
