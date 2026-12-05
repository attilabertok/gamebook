using FluentAssertions;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using static Gamebook.Application.Testing.Common.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Unit.Authoring.BookValidation;

public partial class GamebookValidationTests
{
    public sealed class Validate : GamebookValidationTests
    {
        [Fact]
        public void Should_PreserveIssueOrderingAcrossLocalAndGraphChecks()
        {
            var issues = GamebookValidation.Validate(
                CreateEntryId("1"),
                [
                    CreateEntry(
                        "2",
                        paragraphs: [new Paragraph("[Bob]: hi\n[BOB]: again\n@[Cid] @[CID]")]),
                    CreateEntry(
                        "1",
                        paragraphs: [new Paragraph("Start.")],
                        choices: [CreateChoice(string.Empty, "9")]),
                ]);

            var actual = issues.Select(issue => (issue.Severity, issue.Code, issue.Message, issue.EntryId));
            var expected = new[]
            {
                (ValidationSeverity.Error, "invalid-choice", "Choice 1 in entry 1/2/3/1 must have text.", (EntryId?)CreateEntryId("1")),
                (ValidationSeverity.Error, "broken-target", "Choice 1 in entry 1/2/3/1 targets missing entry 1/2/3/9.", (EntryId?)CreateEntryId("1")),
                (ValidationSeverity.Warning, "unknown-character-mention", "Entry 1/2/3/2 mentions 'Cid', which is not a defined character.", (EntryId?)CreateEntryId("2")),
                (ValidationSeverity.Warning, "unknown-speaker", "Entry 1/2/3/2 has lines spoken by [Bob], which is not a defined character.", (EntryId?)CreateEntryId("2")),
                (ValidationSeverity.Info, "ending", "Entry 1/2/3/2 has no choices.", (EntryId?)CreateEntryId("2")),
                (ValidationSeverity.Warning, "unreachable-entry", "Entry 1/2/3/2 cannot be reached from the configured start 1/2/3/1.", (EntryId?)CreateEntryId("2")),
                (ValidationSeverity.Warning, "no-inbound-reference", "Entry 1/2/3/2 has no inbound references.", (EntryId?)CreateEntryId("2")),
            };

            actual.Should().Equal(expected);
        }

        [Fact]
        public void Should_WarnOncePerUnknownSpeakerIgnoringCaseWithinEachEntry()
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
        public void Should_OmitUnknownSpeakerWarnings_When_ThereAreNoSpeakerTags()
        {
            var issues = GamebookValidation.Validate(CreateEntryId("1"), [CreateEntry("1")]);

            issues.Should().NotContain(issue => issue.Code == "unknown-speaker");
        }

        [Fact]
        public void Should_ReportEntriesInADisconnectedSubgraph()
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
        public void Should_ReportAnEndingAsInformational()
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
        public void Should_WarnAboutAnEmptyPlaceholder()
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
        public void Should_ExemptTheConfiguredStartFromInboundReferenceWarnings()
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
        public void Should_ReportAnInvalidChoice_When_ItsTextIsBlank()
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
        public void Should_IdentifyAMissingChoiceTarget()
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

        [Fact]
        public void Should_ValidateTheBracketedNameRatherThanAnAlias()
        {
            var characters = new[]
            {
                new Character(CharacterName.Create("Mira").Match(n => n, _ => throw new InvalidOperationException()), NameColor.Default),
                new Character(CharacterName.Create("Ivo").Match(n => n, _ => throw new InvalidOperationException()), NameColor.Default),
            };
            var issues = GamebookValidation.Validate(
                CreateEntryId("1"),
                [CreateEntry("1", paragraphs: [new Paragraph("@[Missing](Mira)\n@[Mira](Missing)")])],
                [.. characters],
                MentionSyntax.Aliases);

            var warning = issues.Should().ContainSingle(issue => issue.Code == "unknown-character-mention").Which;
            warning.Message.Should().Contain("'Missing'");
        }

        [Fact]
        public void Should_LeaveAnEmptyAliasLiteralOnlyWhenAliasesAreEnabled()
        {
            var characters = new[]
            {
                new Character(CharacterName.Create("Mira").Match(n => n, _ => throw new InvalidOperationException()), NameColor.Default),
            };
            var entry = CreateEntry("1", paragraphs: [new Paragraph("@[Missing]()")]);

            GamebookValidation.Validate(CreateEntryId("1"), [entry], [.. characters], MentionSyntax.Aliases)
                .Should().NotContain(issue => issue.Code == "unknown-character-mention");
            GamebookValidation.Validate(CreateEntryId("1"), [entry], [.. characters])
                .Should().ContainSingle(issue => issue.Code == "unknown-character-mention")
                .Which.Message.Should().Contain("'Missing'");
        }
    }
}
