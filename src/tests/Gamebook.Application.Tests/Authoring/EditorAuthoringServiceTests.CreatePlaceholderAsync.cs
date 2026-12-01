using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using static Gamebook.Application.Tests.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Authoring;

public sealed partial class EditorAuthoringServiceTests
{
    [Trait("Category", "Component")]
    public sealed class CreatePlaceholderAsync
    {
        [Fact]
        public async Task Should_PersistAnEmptyPlaceholder()
        {
            var placeholderId = CreateEntryId("7C");
            var operationLog = new List<string>();
            var store = new FakeGamebookStore(operationLog);
            var service = new EditorAuthoringService(store, new FakeStartEntryStore());

            var placeholder = AssertSuccess(
                await service.CreatePlaceholderAsync(placeholderId, TestContext.Current.CancellationToken));

            placeholder.Id.Should().Be(placeholderId);
            placeholder.Paragraphs.Should().BeEmpty();
            placeholder.Choices.Should().BeEmpty();
            store.CreateRequests.Should().ContainSingle().Which.Should().Be(placeholder);
            store.SaveRequests.Should().BeEmpty();
            operationLog.Should().Equal(["create-entry:1/2/3/7C"]);
        }

        [Fact]
        public async Task Should_RejectInvalidPlaceholderMetadataBeforePersisting()
        {
            var placeholderId = new EntryId(
                new ActId(" "),
                new ChapterId("2"),
                new SceneId("3"),
                new EntryCode("7C"));
            var store = new FakeGamebookStore();
            var service = new EditorAuthoringService(store, new FakeStartEntryStore());

            var error = AssertFailure(
                await service.CreatePlaceholderAsync(placeholderId, TestContext.Current.CancellationToken));

            error.Should().BeOfType<InvalidEntryDraft>();
            store.CreateRequests.Should().BeEmpty();
            store.SaveRequests.Should().BeEmpty();
        }

        [Fact]
        public async Task Should_PreserveTheExistingEntry_When_APlaceholderConflicts()
        {
            var placeholderId = CreateEntryId("7C");
            var existingEntry = CreateEntry(
                "7C",
                paragraphs: [new Paragraph("Existing prose."), new Paragraph("Existing details.")],
                choices: [CreateChoice("Keep exploring", "7D")]);
            var store = new FakeGamebookStore()
                .WithEntries(existingEntry, CreateEntry("7D"));
            var service = new EditorAuthoringService(store, new FakeStartEntryStore());

            var error = AssertFailure(
                await service.CreatePlaceholderAsync(placeholderId, TestContext.Current.CancellationToken));

            var conflict = error.Should().BeOfType<EntryAlreadyExists>().Which;
            conflict.Id.Should().Be(placeholderId);
            store.CreateRequests.Should().ContainSingle();
            store.SaveRequests.Should().BeEmpty();
            AssertSuccess(await store.LoadEntry(placeholderId, TestContext.Current.CancellationToken)).Should().Be(existingEntry);
        }
    }
}
