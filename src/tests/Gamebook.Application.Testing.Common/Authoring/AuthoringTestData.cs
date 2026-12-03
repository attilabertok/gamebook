using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Domain;
using Gamebook.Domain.Ids;

namespace Gamebook.Application.Testing.Common.Authoring;

internal static class AuthoringTestData
{
    public static ValidationIssue AssertIssue(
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

    public static SaveEntryCommand CreateCommand(
        string act = "1",
        string chapter = "2",
        string scene = "3",
        string code = "4A",
        string text = "A quiet room.",
        params SaveChoiceCommand[] choices) =>
        new(
            new EntryDraftIdentity(act, chapter, scene, code),
            text,
            [.. choices]);

    public static Entry CreateEntry(
        string code,
        Paragraph[]? paragraphs = null,
        Choice[]? choices = null) =>
        new(
            CreateEntryId(code),
            [.. paragraphs ?? [new Paragraph($"Entry {code}.")]],
            [.. choices ?? []]);

    public static Choice CreateChoice(string text, string targetCode) =>
        new(text, CreateEntryId(targetCode));

    public static EntryId CreateEntryId(string code) =>
        new(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode(code));
}
