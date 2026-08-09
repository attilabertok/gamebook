using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Domain;

namespace Gamebook.Application.Tests.Authoring;

public sealed class GamebookValidationTests
{
    [Fact]
    public void ReachableFrom_AllConnectedEntries_ReturnsEveryVisitedEntry()
    {
        var reachable = GamebookValidation.ReachableFrom(
            CreateEntryId("1"),
            CreateEntryMap(
                CreateEntry("1", choices: [CreateChoice("To 2", "2"), CreateChoice("To 3", "3")]),
                CreateEntry("2", choices: [CreateChoice("To 4", "4")]),
                CreateEntry("3", choices: [CreateChoice("To 4", "4")]),
                CreateEntry("4", choices: [CreateChoice("Back to 2", "2")])));

        Assert.Equal(["1", "2", "3", "4"], EntryCodes(reachable));
    }

    [Fact]
    public void ReachableFrom_Cycle_CompletesWithoutRevisitingEntries()
    {
        var reachable = GamebookValidation.ReachableFrom(
            CreateEntryId("1"),
            CreateEntryMap(
                CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                CreateEntry("2", choices: [CreateChoice("To 3", "3")]),
                CreateEntry("3", choices: [CreateChoice("Back to 1", "1")])));

        Assert.Equal(["1", "2", "3"], EntryCodes(reachable));
    }

    [Fact]
    public void ReachableFrom_SelfCycle_CompletesWithoutLooping()
    {
        var reachable = GamebookValidation.ReachableFrom(
            CreateEntryId("1"),
            CreateEntryMap(
                CreateEntry("1", choices: [CreateChoice("Wait", "1")])));

        Assert.Equal(["1"], EntryCodes(reachable));
    }

    [Fact]
    public void Validate_DisconnectedSubgraph_ReportsUnreachableEntries()
    {
        var issues = GamebookValidation.Validate(
            CreateEntryId("1"),
            [
                CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                CreateEntry("2", choices: [CreateChoice("Back to 1", "1")]),
                CreateEntry("3", choices: [CreateChoice("To 4", "4")]),
                CreateEntry("4", choices: [CreateChoice("Back to 3", "3")]),
            ]);

        Assert.Equal(2, issues.Length);
        AssertIssue(issues, ValidationSeverity.Warning, "unreachable-entry", "3");
        AssertIssue(issues, ValidationSeverity.Warning, "unreachable-entry", "4");
    }

    [Fact]
    public void Validate_EndingEntry_ReportsInformationalIssue()
    {
        var issues = GamebookValidation.Validate(
            CreateEntryId("1"),
            [
                CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                CreateEntry("2"),
            ]);

        var issue = Assert.Single(issues);
        Assert.Equal(ValidationSeverity.Info, issue.Severity);
        Assert.Equal("ending", issue.Code);
        Assert.Equal("2", issue.EntryId!.Value.Code.Value);
        Assert.False(string.IsNullOrWhiteSpace(issue.Message));
    }

    [Fact]
    public void Validate_EmptyPlaceholder_ReportsWarning()
    {
        var issues = GamebookValidation.Validate(
            CreateEntryId("1"),
            [
                CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                CreateEntry(
                    "2",
                    paragraphs: [],
                    choices: [CreateChoice("Back to 1", "1")]),
            ]);

        var issue = Assert.Single(issues);
        Assert.Equal(ValidationSeverity.Warning, issue.Severity);
        Assert.Equal("empty-entry", issue.Code);
        Assert.Equal("2", issue.EntryId!.Value.Code.Value);
        Assert.False(string.IsNullOrWhiteSpace(issue.Message));
    }

    [Fact]
    public void Validate_NoInboundReference_DoesNotFlagConfiguredStart()
    {
        var issues = GamebookValidation.Validate(
            CreateEntryId("1"),
            [
                CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                CreateEntry("2", choices: [CreateChoice("Back to 1", "1")]),
                CreateEntry("3", choices: [CreateChoice("Side entrance", "2")]),
            ]);

        AssertIssue(issues, ValidationSeverity.Warning, "no-inbound-reference", "3");
        AssertIssue(issues, ValidationSeverity.Warning, "unreachable-entry", "3");
        Assert.DoesNotContain(
            issues,
            issue => issue.Code == "no-inbound-reference"
                && issue.EntryId is { } entryId
                && entryId.Code.Value == "1");
    }

    [Fact]
    public void Validate_BlankChoiceText_ReportsInvalidChoiceError()
    {
        var issues = GamebookValidation.Validate(
            CreateEntryId("1"),
            [
                CreateEntry("1", choices: [CreateChoice(" \t ", "2")]),
                CreateEntry("2", choices: [CreateChoice("Back to 1", "1")]),
            ]);

        var issue = Assert.Single(issues);
        Assert.Equal(ValidationSeverity.Error, issue.Severity);
        Assert.Equal("invalid-choice", issue.Code);
        Assert.Equal("1", issue.EntryId!.Value.Code.Value);
        Assert.Contains("Choice 1", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_BrokenTarget_ReportsError()
    {
        var issues = GamebookValidation.Validate(
            CreateEntryId("1"),
            [
                CreateEntry("1", choices: [CreateChoice("To 9", "9")]),
            ]);

        var issue = Assert.Single(issues);
        Assert.Equal(ValidationSeverity.Error, issue.Severity);
        Assert.Equal("broken-target", issue.Code);
        Assert.Equal("1", issue.EntryId!.Value.Code.Value);
        Assert.Contains("9", issue.Message, StringComparison.Ordinal);
    }

    private static ValidationIssue AssertIssue(
        ImmutableArray<ValidationIssue> issues,
        ValidationSeverity severity,
        string code,
        string entryCode)
    {
        var issue = Assert.Single(
            issues.Where(issue =>
                issue.Severity == severity
                && issue.Code == code
                && issue.EntryId is { } entryId
                && entryId.Code.Value == entryCode));

        Assert.False(string.IsNullOrWhiteSpace(issue.Message));
        return issue;
    }

    private static string[] EntryCodes(ImmutableHashSet<EntryId> entryIds) =>
        entryIds
            .Select(entryId => entryId.Code.Value)
            .Order(StringComparer.Ordinal)
            .ToArray();

    private static ImmutableDictionary<EntryId, Entry> CreateEntryMap(params Entry[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Id);

    private static Entry CreateEntry(
        string code,
        Paragraph[]? paragraphs = null,
        Choice[]? choices = null) =>
        new(
            CreateEntryId(code),
            (paragraphs ?? [new Paragraph($"Entry {code}.")]).ToImmutableArray(),
            (choices ?? []).ToImmutableArray());

    private static Choice CreateChoice(string text, string targetCode) =>
        new(text, CreateEntryId(targetCode));

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode(code));
}
