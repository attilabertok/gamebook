using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using static Gamebook.Application.Tests.Authoring.AuthoringTestData;

namespace Gamebook.Application.Tests.Authoring;

public sealed partial class EditorAuthoringServiceTests
{
    [Trait("Category", "Component")]
    public sealed class DeleteEntryAsync
    {
        [Fact]
        public async Task Should_ReturnTheInboundReferencesThatPreventDeletion()
        {
            var operationLog = new List<string>();
            var targetId = CreateEntryId("4A");
            var references = ImmutableArray.Create(
                new EntryReference(CreateEntryId("3B"), "Enter the library"),
                new EntryReference(CreateEntryId("5C"), "Go back downstairs"));
            var store = new FakeGamebookStore(operationLog)
                .WithEntries(CreateEntry("4A"))
                .WithInboundReferences(targetId, references);
            var startStore = new FakeStartEntryStore(operationLog);
            var service = new EditorAuthoringService(store, startStore);

            var error = AssertFailure(
                await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

            var blocked = error.Should().BeOfType<EntryHasInboundReferences>().Which;
            blocked.Id.Should().Be(targetId);
            blocked.References.Should().Equal(references);
            var request = store.DeleteRequests.Should().ContainSingle().Which;
            request.Id.Should().Be(targetId);
            startStore.LoadCallCount.Should().Be(0);
            store.ContainsEntry(targetId).Should().BeTrue();
            operationLog.Should().Equal(["delete-entry:1/2/3/4A"]);
        }

        [Fact]
        public async Task Should_RetainTheEntry_When_ItBecomesTheConfiguredStartDuringDeletion()
        {
            var operationLog = new List<string>();
            var targetId = CreateEntryId("4A");
            var store = new FakeGamebookStore(operationLog)
                .WithEntries(CreateEntry("4A"))
                .WithConfiguredStartAtDelete(targetId);
            var startStore = new FakeStartEntryStore(operationLog)
                .WithLoadedStart(Option<EntryId>.None());
            var service = new EditorAuthoringService(store, startStore);

            var error = AssertFailure(
                await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

            var configuredStart = error.Should().BeOfType<EntryIsConfiguredStart>().Which;
            configuredStart.Id.Should().Be(targetId);
            var request = store.DeleteRequests.Should().ContainSingle().Which;
            request.Id.Should().Be(targetId);
            store.ContainsEntry(targetId).Should().BeTrue();
            startStore.LoadCallCount.Should().Be(0);
            operationLog.Should().Equal(["delete-entry:1/2/3/4A"]);
        }

        [Fact]
        public async Task Should_DeleteAnUnreferencedEntry_When_ItIsNotTheConfiguredStart()
        {
            var operationLog = new List<string>();
            var targetId = CreateEntryId("4A");
            var store = new FakeGamebookStore(operationLog)
                .WithEntries(CreateEntry("4A"));
            var startStore = new FakeStartEntryStore(operationLog);
            var service = new EditorAuthoringService(store, startStore);

            var deleted = AssertSuccess(
                await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

            deleted.Should().Be(Unit.Value);
            var request = store.DeleteRequests.Should().ContainSingle().Which;
            request.Id.Should().Be(targetId);
            startStore.LoadCallCount.Should().Be(0);
            store.ContainsEntry(targetId).Should().BeFalse();
            operationLog.Should().Equal(["delete-entry:1/2/3/4A"]);
        }

        [Fact]
        public async Task Should_DeleteAtomicallyWithoutReadingTheStartStore()
        {
            var targetId = CreateEntryId("4A");
            var store = new FakeGamebookStore()
                .WithEntries(CreateEntry("4A"));
            var startStore = new FakeStartEntryStore()
                .WithLoadFailure(new DatabaseFailure("delete should not read start store"));
            var service = new EditorAuthoringService(store, startStore);

            var deleted = AssertSuccess(
                await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

            deleted.Should().Be(Unit.Value);
            startStore.LoadCallCount.Should().Be(0);
            store.DeleteRequests.Should().ContainSingle();
            store.ContainsEntry(targetId).Should().BeFalse();
        }

        [Fact]
        public async Task Should_ForwardTheCancellationTokenToTheAtomicDelete()
        {
            using var cancellation = new CancellationTokenSource();
            var targetId = CreateEntryId("4A");
            var store = new FakeGamebookStore()
                .WithEntries(CreateEntry("4A"));
            var startStore = new FakeStartEntryStore()
                .WithLoadFailure(new DatabaseFailure("delete should not read start store"));
            var service = new EditorAuthoringService(store, startStore);

            var deleted = AssertSuccess(await service.DeleteEntryAsync(targetId, cancellation.Token));

            deleted.Should().Be(Unit.Value);
            startStore.LoadCancellationTokens.Should().BeEmpty();
            var request = store.DeleteRequests.Should().ContainSingle().Which;
            request.CancellationToken.Should().Be(cancellation.Token);
        }
    }
}
