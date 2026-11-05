using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Ids;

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

        EntryCodes(reachable).Should().Equal(["1", "2", "3", "4"]);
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

        EntryCodes(reachable).Should().Equal(["1", "2", "3"]);
    }

    [Fact]
    public void ReachableFrom_SelfCycle_CompletesWithoutLooping()
    {
        var reachable = GamebookValidation.ReachableFrom(
            CreateEntryId("1"),
            CreateEntryMap(
                CreateEntry("1", choices: [CreateChoice("Wait", "1")])));

        EntryCodes(reachable).Should().Equal(["1"]);
    }

    [Fact]
    public void Validate_UnknownSpeakers_WarnOncePerDistinctSpeakerPerEntryCaseInsensitively()
    {
        var known = new Character(CharacterName.Create("Ann").Match(n => n, _ => throw new InvalidOperationException()), NameColor.Default);

        var issues = GamebookValidation.Validate(
            CreateEntryId("1"),
            [
                CreateEntry(
                    "1",
                    paragraphs:
                    [
                        new Paragraph("[ann]: hi\n[Bob]: yo\n[BOB]: again"),
                        new Paragraph("[Cid]: hey"),
                    ]),
            ],
            [known]);

        var warnings = issues.Where(issue => issue.Code == "unknown-speaker").ToList();
        warnings.Should().HaveCount(2);
        warnings.Should().OnlyContain(issue => issue.Severity == ValidationSeverity.Warning && issue.EntryId == CreateEntryId("1"));
        warnings[0].Message.Should().Contain("Bob");
        warnings[1].Message.Should().Contain("Cid");
    }

    [Fact]
    public void Validate_WithoutSpeakerTags_EmitsNoUnknownSpeakerIssues()
    {
        var issues = GamebookValidation.Validate(CreateEntryId("1"), [CreateEntry("1")]);

        issues.Should().NotContain(issue => issue.Code == "unknown-speaker");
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

        issues.Length.Should().Be(2);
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

        var issue = issues.Should().ContainSingle().Which;
        issue.Severity.Should().Be(ValidationSeverity.Info);
        issue.Code.Should().Be("ending");
        issue.EntryId!.Value.Code.Value.Should().Be("2");
        string.IsNullOrWhiteSpace(issue.Message).Should().BeFalse();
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

        var issue = issues.Should().ContainSingle().Which;
        issue.Severity.Should().Be(ValidationSeverity.Warning);
        issue.Code.Should().Be("empty-entry");
        issue.EntryId!.Value.Code.Value.Should().Be("2");
        string.IsNullOrWhiteSpace(issue.Message).Should().BeFalse();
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
        issues.Should().NotContain(issue => issue.Code == "no-inbound-reference"
                && issue.EntryId.HasValue
                && issue.EntryId.Value.Code.Value == "1");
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

        var issue = issues.Should().ContainSingle().Which;
        issue.Severity.Should().Be(ValidationSeverity.Error);
        issue.Code.Should().Be("invalid-choice");
        issue.EntryId!.Value.Code.Value.Should().Be("1");
        issue.Message.Should().Contain("Choice 1");
    }

    [Fact]
    public void Validate_BrokenTarget_ReportsError()
    {
        var issues = GamebookValidation.Validate(
            CreateEntryId("1"),
            [
                CreateEntry("1", choices: [CreateChoice("To 9", "9")]),
            ]);

        var issue = issues.Should().ContainSingle().Which;
        issue.Severity.Should().Be(ValidationSeverity.Error);
        issue.Code.Should().Be("broken-target");
        issue.EntryId!.Value.Code.Value.Should().Be("1");
        issue.Message.Should().Contain("9");
    }

    private static ValidationIssue AssertIssue(
        ImmutableArray<ValidationIssue> issues,
        ValidationSeverity severity,
        string code,
        string entryCode)
    {
        var issue = issues.Where(issue =>
                issue.Severity == severity
                && issue.Code == code
                && issue.EntryId is { } entryId
                && entryId.Code.Value == entryCode).Should().ContainSingle().Which;

        string.IsNullOrWhiteSpace(issue.Message).Should().BeFalse();
        return issue;
    }

    private static string[] EntryCodes(ImmutableHashSet<EntryId> entryIds) =>
    [
        .. entryIds
            .Select(entryId => entryId.Code.Value)
            .Order(StringComparer.Ordinal)
    ];

    private static ImmutableDictionary<EntryId, Entry> CreateEntryMap(params Entry[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Id);

    private static Entry CreateEntry(
        string code,
        Paragraph[]? paragraphs = null,
        Choice[]? choices = null) =>
        new(
            CreateEntryId(code),
            [.. paragraphs ?? [new Paragraph($"Entry {code}.")]],
            [.. choices ?? []]);

    private static Choice CreateChoice(string text, string targetCode) =>
        new(text, CreateEntryId(targetCode));

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode(code));
}
