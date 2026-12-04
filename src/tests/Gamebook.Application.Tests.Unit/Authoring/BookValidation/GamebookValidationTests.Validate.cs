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
    }
}
