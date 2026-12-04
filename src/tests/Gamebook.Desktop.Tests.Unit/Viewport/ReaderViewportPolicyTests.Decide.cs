using Avalonia;
using FluentAssertions;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Viewport;
using Gamebook.Domain.Foundation;
using Gamebook.Testing.Common;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Tests.Unit.Viewport;

public partial class ReaderViewportPolicyTests
{
    public sealed class Decide : ReaderViewportPolicyTests
    {
        [Theory]
        [InlineData(ReaderActionKind.Start)]
        [InlineData(ReaderActionKind.FollowChoice)]
        [InlineData(ReaderActionKind.Restart)]
        public void Should_RevealTheCurrentPassage_When_StartingFollowingAChoiceOrRestarting(ReaderActionKind action)
        {
            var transition = Transition(action, UiOperationOutcome.Completed);
            ReaderViewportPolicy.Decide(transition).Intent.Should().Be(ReaderViewportIntent.RevealCurrentPassage);
        }

        [Theory]
        [InlineData(UiOperationOutcome.Failed)]
        [InlineData(UiOperationOutcome.Cancelled)]
        public void Should_KeepTheViewport_When_NavigationFailsOrIsCancelled(UiOperationOutcome outcome)
        {
            ReaderViewportPolicy.Decide(Transition(ReaderActionKind.FollowChoice, outcome))
                .Intent.Should().Be(ReaderViewportIntent.Keep);
        }

        [Theory]
        [InlineData(ReaderActionKind.Back)]
        [InlineData(ReaderActionKind.Forward)]
        public void Should_RestoreTheSavedOffsetOrRevealThePassage_When_NavigatingHistory(ReaderActionKind action)
        {
            var fixture = new GamebookFixture();
            var snapshot = new ReaderViewportSnapshot(new Vector(0, fixture.Data.Random.Double(1, 1000)), Option<int>.None());
            var transition = Transition(action, UiOperationOutcome.Completed);
            ReaderViewportPolicy.Decide(transition).Intent.Should().Be(ReaderViewportIntent.RevealCurrentPassage);
            var restore = ReaderViewportPolicy.Decide(transition with { Saved = Option<ReaderViewportSnapshot>.Some(snapshot) });
            restore.Intent.Should().Be(ReaderViewportIntent.RestoreOffset);
            restore.Saved.Match(value => value, () => throw new InvalidOperationException()).Should().Be(snapshot);
        }
    }
}
