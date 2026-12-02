using AutoFixture;
using Avalonia;
using FluentAssertions;
using Gamebook.Desktop.Services;
using Gamebook.Desktop.ViewModels;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Testing.Common;
using Gamebook.UI;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Tests;

public sealed class ReaderViewportPolicyTests
{
    [Fact]
    public void Should_KeepSeparateViewportSnapshots_When_PathsConvergeOrRevisitAnEntry()
    {
        var fixture = new GamebookFixture();
        var opening = fixture.Create<Entry>();
        var left = fixture.Create<Entry>();
        var right = fixture.Create<Entry>();
        var ending = fixture.Create<Entry>();
        var first = new ReadingFrame([opening, left, ending]);
        var second = new ReadingFrame([opening, right, ending]);
        var cycle = new ReadingFrame([opening, left, opening]);
        var snapshots = fixture.CreateMany<double>(3)
            .Select(offset => new ReaderViewportSnapshot(new Vector(0, offset), Option<int>.None())).ToArray();
        var history = ReaderViewportHistory.Empty.Remember(first, snapshots[0]).Remember(second, snapshots[1]).Remember(cycle, snapshots[2]);
        history.Count.Should().Be(3);
        history.Find(first).Match(value => value, () => throw new InvalidOperationException()).Should().Be(snapshots[0]);
        history.Find(second).Match(value => value, () => throw new InvalidOperationException()).Should().Be(snapshots[1]);
        history.Find(cycle).Match(value => value, () => throw new InvalidOperationException()).Should().Be(snapshots[2]);
        var pruned = history.Prune([first, cycle]);
        pruned.Count.Should().Be(2);
        pruned.Find(second).Match(_ => false, () => true).Should().BeTrue();
        history.Count.Should().Be(3);
    }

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

    [Fact]
    public void Should_LocateTheCurrentPassageByOccurrence_When_APathRevisitsAnEntry()
    {
        var fixture = new GamebookFixture();
        var first = fixture.Create<Entry>();
        var second = fixture.Create<Entry>();
        var frame = new ReadingFrame(
            [first, second, first],
            [new Choice(fixture.Data.Lorem.Sentence(), second.Id), new Choice(fixture.Data.Lorem.Sentence(), first.Id)]);
        var presentation = ReaderStoryProjection.Build(frame, CharacterPalette.Empty);
        presentation.CurrentPassageStartIndex.Match(index => index, () => throw new InvalidOperationException())
            .Should().Be(first.Paragraphs.Length + second.Paragraphs.Length + 4);
        presentation.Items.SelectMany(item => item.Lines.Select(line => line.Text))
            .Should().Equal(frame.Story.SelectMany(item => item.Lines.Select(line => line.Text)));
        new ReadingFrame([first]).Equals(frame).Should().BeFalse();
    }

    private static ReaderViewportTransition Transition(ReaderActionKind action, UiOperationOutcome outcome) =>
        new(action, outcome, Option<ReaderViewportSnapshot>.None(), Option<int>.Some(0));
}
