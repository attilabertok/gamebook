using AutoFixture.Xunit3;
using FluentAssertions;
using Gamebook.Application.Reading;
using Gamebook.Application.Testing.Common;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Reading.Messages;
using Gamebook.Testing.Common;
using Gamebook.Testing.Common.AutoData;

namespace Gamebook.Application.Tests.Component.Reading;

public sealed partial class ReaderControllerTests
{
    public sealed class DispatchAsync
    {
        [Theory]
        [GamebookAutoData]
        public async Task Should_LoadTheSelectedEntry_When_ReadingStarts(
            [Frozen(Matching.ImplementedInterfaces)] FakeEntrySource source,
            ReaderController controller)
        {
            var entryA = CreateEntry("A", ["A-1", "A-2"], "B");
            source.WithEntry(entryA);

            var state = await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

            state.Should().BeSameAs(controller.State);
            state.IsLoading.Should().BeFalse();
            state.Current.Should()
                .HaveTrail("A")
                .And.HaveTranscript("A-1", "A-2")
                .And.HaveChoices("Choose B");
            state.Back.Should().BeEmpty();
            state.Forward.Should().BeEmpty();
            source.LoadedIds.Should().Equal([entryA.Id]);
        }

        [Fact]
        public async Task Should_RestoreNavigationHistoryAndReloadTheStart_When_GoingBackForwardAndRestarting()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C");
            var entryC = CreateEntry("C", ["C-1"]);
            var source = new FakeEntrySource()
                .WithEntry(entryA)
                .WithEntry(entryB)
                .WithEntry(entryC);
            var controller = new ReaderController(source);

            await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);
            await controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken);
            await controller.DispatchAsync(new FollowEntry(entryC.Id), TestContext.Current.CancellationToken);

            controller.State.Current.Should().HaveTrail("A", "B", "C");
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id, entryC.Id]);

            await controller.DispatchAsync(new GoBack(), TestContext.Current.CancellationToken);

            controller.State.Current.Should().HaveTrail("A", "B");
            controller.State.Back.Should().HaveTrails(["A"]);
            controller.State.Forward.Should().HaveTrails(["A", "B", "C"]);
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id, entryC.Id]);

            await controller.DispatchAsync(new GoForward(), TestContext.Current.CancellationToken);

            controller.State.Current.Should().HaveTrail("A", "B", "C");
            controller.State.Back.Should().HaveTrails(["A", "B"], ["A"]);
            controller.State.Forward.Should().BeEmpty();
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id, entryC.Id]);

            await controller.DispatchAsync(new Restart(), TestContext.Current.CancellationToken);

            controller.State.Current.Should().HaveTrail("A");
            controller.State.Back.Should().BeEmpty();
            controller.State.Forward.Should().BeEmpty();
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id, entryC.Id, entryA.Id]);
        }

        [Fact]
        public async Task Should_PreserveTheCurrentFrameAndHistory_When_TheFollowedEntryCannotBeLoaded()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C", "D");
            var entryC = CreateEntry("C", ["C-1"]);
            var targetD = CreateEntryId("D");
            var source = new FakeEntrySource()
                .WithEntry(entryA)
                .WithEntry(entryB)
                .WithEntry(entryC)
                .WithFailure(targetD, new EntryNotFound(targetD));
            var controller = new ReaderController(source);

            await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);
            await controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken);
            await controller.DispatchAsync(new FollowEntry(entryC.Id), TestContext.Current.CancellationToken);
            await controller.DispatchAsync(new GoBack(), TestContext.Current.CancellationToken);

            var beforeFailure = controller.State;

            await controller.DispatchAsync(new FollowEntry(targetD), TestContext.Current.CancellationToken);

            controller.State.Should().Be(beforeFailure);
            controller.State.IsLoading.Should().BeFalse();
            controller.State.Current.Should().HaveTrail("A", "B");
            controller.State.Back.Should().HaveTrails(["A"]);
            controller.State.Forward.Should().HaveTrails(["A", "B", "C"]);
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id, entryC.Id, targetD]);
        }

        [Fact]
        public async Task Should_PreserveStateAndSkipTheLoad_When_DispatchIsAlreadyCancelled()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"]);
            var source = new FakeEntrySource()
                .WithEntry(entryA)
                .WithCancellableEntry(entryB);
            var controller = new ReaderController(source);

            await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

            var priorState = controller.State;
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();

            await FluentActions.Awaiting(() => controller.DispatchAsync(new FollowEntry(entryB.Id), cancellation.Token)).Should().ThrowExactlyAsync<OperationCanceledException>();

            controller.State.Should().Be(priorState);
            controller.State.IsLoading.Should().BeFalse();
            source.LoadedIds.Should().Equal([entryA.Id]);
            source.LoadCancellationTokens.Should().Equal([TestContext.Current.CancellationToken]);
        }

        [Fact]
        public async Task Should_RestorePriorStateAndRethrow_When_LoadingThrowsAnUnexpectedException()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"]);
            var exception = new InvalidOperationException("boom");
            var source = new FakeEntrySource()
                .WithEntry(entryA)
                .WithEntry(entryB)
                .WithThrownException(entryB.Id, exception);
            var controller = new ReaderController(source);

            await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

            var priorState = controller.State;
            var thrown = (await FluentActions.Awaiting(() => controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>()).Which;

            thrown.Should().BeSameAs(exception);
            controller.State.Should().Be(priorState);
            controller.State.IsLoading.Should().BeFalse();
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id]);
        }

        [Fact]
        public async Task Should_RestorePriorStateAndPropagateCancellation_When_CancelledAfterLoading()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"]);
            using var cancellation = new CancellationTokenSource();
            var source = new FakeEntrySource()
                .WithEntry(entryA)
                .WithEntry(entryB)
                .WithCancellationRequestedAfterSuccessfulLoad(entryB.Id, cancellation);
            var controller = new ReaderController(source);

            await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

            var priorState = controller.State;

            await FluentActions.Awaiting(() => controller.DispatchAsync(new FollowEntry(entryB.Id), cancellation.Token)).Should().ThrowAsync<OperationCanceledException>();

            controller.State.Should().Be(priorState);
            controller.State.IsLoading.Should().BeFalse();
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id]);
            source.LoadCancellationTokens.Should().Equal([TestContext.Current.CancellationToken, cancellation.Token]);
        }

        [Fact]
        public async Task Should_FollowEntriesInOrder_When_DispatchesOverlap()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C");
            var entryC = CreateEntry("C", ["C-1"]);
            var source = new FakeEntrySource()
                .WithEntry(entryA)
                .WithDelayedEntry(entryB)
                .WithEntry(entryC);
            var controller = new ReaderController(source);

            await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

            var followBTask = controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken);
            await source.WaitForDelayedLoadToStartAsync(entryB.Id, TestContext.Current.CancellationToken);

            var followCTask = controller.DispatchAsync(new FollowEntry(entryC.Id), TestContext.Current.CancellationToken);

            source.ReleaseDelayedEntry(entryB.Id);

            await Task.WhenAll(followBTask, followCTask);

            controller.State.IsLoading.Should().BeFalse();
            controller.State.Current.Should().HaveTrail("A", "B", "C");
            controller.State.Back.Should().HaveTrails(["A", "B"], ["A"]);
            controller.State.Forward.Should().BeEmpty();
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id, entryC.Id]);
        }

        [Fact]
        public async Task Should_SkipTheLoadAndRetainTheCompletedNavigation_When_AQueuedDispatchIsCancelled()
        {
            var entryA = CreateEntry("A", ["A-1"], "B");
            var entryB = CreateEntry("B", ["B-1"], "C");
            var entryC = CreateEntry("C", ["C-1"]);
            var source = new FakeEntrySource()
                .WithEntry(entryA)
                .WithDelayedEntry(entryB)
                .WithEntry(entryC);
            var controller = new ReaderController(source);

            await controller.DispatchAsync(new StartReading(entryA.Id), TestContext.Current.CancellationToken);

            var followBTask = controller.DispatchAsync(new FollowEntry(entryB.Id), TestContext.Current.CancellationToken);
            await source.WaitForDelayedLoadToStartAsync(entryB.Id, TestContext.Current.CancellationToken);

            using var cancellation = new CancellationTokenSource();
            var queuedFollowTask = controller.DispatchAsync(new FollowEntry(entryC.Id), cancellation.Token);
            await cancellation.CancelAsync();

            source.ReleaseDelayedEntry(entryB.Id);

            await followBTask;
            await FluentActions.Awaiting(() => queuedFollowTask).Should().ThrowAsync<OperationCanceledException>();

            controller.State.IsLoading.Should().BeFalse();
            controller.State.Current.Should().HaveTrail("A", "B");
            controller.State.Back.Should().HaveTrails(["A"]);
            controller.State.Forward.Should().BeEmpty();
            source.LoadedIds.Should().Equal([entryA.Id, entryB.Id]);
        }
    }
}
