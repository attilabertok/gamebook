using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using static Gamebook.Application.Testing.Common.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Component.Authoring;

public sealed partial class EditorAuthoringServiceTests
{
    public sealed class ValidateGamebookAsync
    {
        [Theory]
        [MemberData(nameof(StartStoreReaderErrors), MemberType = typeof(EditorAuthoringServiceTests))]
        public async Task Should_MapTheReaderError_When_SavingTheSelectedStartFails(ReaderErrorBase readerError)
        {
            var store = new FakeGamebookStore()
                .WithEntries(CreateEntry("1"), CreateEntry("2"));
            var startStore = new FakeStartEntryStore()
                .WithLoadedStart(Option<EntryId>.None())
                .WithSaveFailure(readerError);
            var service = new EditorAuthoringService(store, startStore);

            var error = AssertFailure(
                await service.ValidateGamebookAsync(
                    Option<EntryId>.Some(CreateEntryId("1")),
                    TestContext.Current.CancellationToken));

            AssertMappedReaderError(readerError, error);
            store.LoadEntriesCallCount.Should().Be(0);
        }

        [Fact]
        public async Task Should_ValidateFromThePersistedStart_When_ASelectionIsAlsoSupplied()
        {
            var store = new FakeGamebookStore()
                .WithEntries(
                    CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                    CreateEntry("2"));
            var startStore = new FakeStartEntryStore()
                .WithLoadedStart(Option<EntryId>.Some(CreateEntryId("2")));
            var service = new EditorAuthoringService(store, startStore);

            var issues = AssertSuccess(
                await service.ValidateGamebookAsync(
                    Option<EntryId>.Some(CreateEntryId("1")),
                    TestContext.Current.CancellationToken));

            AssertIssue(issues, ValidationSeverity.Warning, "unreachable-entry", "1");
            AssertIssue(issues, ValidationSeverity.Warning, "no-inbound-reference", "1");
            AssertIssue(issues, ValidationSeverity.Info, "ending", "2");
            startStore.SaveRequests.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_RequireASelection_When_NoStartIsConfigured()
        {
            var store = new FakeGamebookStore()
                .WithEntries(CreateEntry("1"));
            var startStore = new FakeStartEntryStore()
                .WithLoadedStart(Option<EntryId>.None());
            var service = new EditorAuthoringService(store, startStore);

            var error = AssertFailure(
                await service.ValidateGamebookAsync(
                    Option<EntryId>.None(),
                    TestContext.Current.CancellationToken));

            error.Should().BeOfType<StartEntrySelectionRequired>();
            store.LoadEntriesCallCount.Should().Be(0);
            startStore.SaveRequests.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_PersistTheSelectedStartBeforeValidating()
        {
            var operationLog = new List<string>();
            var selectedStart = CreateEntryId("1");
            var store = new FakeGamebookStore(operationLog)
                .WithEntries(
                    CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                    CreateEntry("2"));
            var startStore = new FakeStartEntryStore(operationLog)
                .WithLoadedStart(Option<EntryId>.None());
            var service = new EditorAuthoringService(store, startStore);

            var issues = AssertSuccess(
                await service.ValidateGamebookAsync(
                    Option<EntryId>.Some(selectedStart),
                    TestContext.Current.CancellationToken));

            operationLog.Should().Equal(["load-start", "save-start:1/2/3/1", "load-entries"]);
            AssertOptionSome(startStore.SaveRequests.Single(), selectedStart);
            var ending = issues.Should().ContainSingle().Which;
            ending.Severity.Should().Be(ValidationSeverity.Info);
            ending.Code.Should().Be("ending");
            ending.EntryId!.Value.Code.Value.Should().Be("2");
        }

        [Fact]
        public async Task Should_WarnAboutSpeakersMissingFromTheCharacterList()
        {
            var store = new FakeGamebookStore()
                .WithEntries(CreateEntry("1", paragraphs: [new Paragraph("[Ann]: hi\n[Bob]: yo")]));
            store.Characters.Add(new Character(CreateName("ann"), NameColor.Default));
            var startStore = new FakeStartEntryStore().WithLoadedStart(Option<EntryId>.Some(CreateEntryId("1")));
            var service = new EditorAuthoringService(store, startStore);

            var issues = AssertSuccess(
                await service.ValidateGamebookAsync(Option<EntryId>.None(), TestContext.Current.CancellationToken));

            var warning = issues.Should().ContainSingle(issue => issue.Code == "unknown-speaker").Which;
            warning.Severity.Should().Be(ValidationSeverity.Warning);
            warning.Message.Should().Contain("Bob");
        }

        [Theory]
        [InlineData(MentionSyntax.Legacy, 2)]
        [InlineData(MentionSyntax.Aliases, 0)]
        public async Task Should_ValidateTheWholeParagraphUsingTheSelectedMentionSyntax(
            MentionSyntax syntax,
            int expectedMentionWarnings)
        {
            var store = new FakeGamebookStore()
                .WithEntries(CreateEntry(
                    "1",
                    paragraphs: [new Paragraph("@[Ann](open\n@[Bob](captain))")]));
            var startStore = new FakeStartEntryStore()
                .WithLoadedStart(Option<EntryId>.Some(CreateEntryId("1")));
            var service = new EditorAuthoringService(store, startStore, syntax);

            var issues = AssertSuccess(
                await service.ValidateGamebookAsync(Option<EntryId>.None(), TestContext.Current.CancellationToken));

            var warnings = issues.Where(issue => issue.Code == "unknown-character-mention").ToArray();
            warnings.Should().HaveCount(expectedMentionWarnings);
            if (syntax == MentionSyntax.Legacy)
            {
                warnings.Select(issue => issue.Message).Should().Contain(message => message.Contains("'Ann'", StringComparison.Ordinal));
                warnings.Select(issue => issue.Message).Should().Contain(message => message.Contains("'Bob'", StringComparison.Ordinal));
            }
        }
    }
}
