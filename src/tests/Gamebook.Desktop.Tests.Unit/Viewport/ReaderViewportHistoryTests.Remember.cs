using AutoFixture;
using Avalonia;
using FluentAssertions;
using Gamebook.Desktop.Viewport;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Reading;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Viewport;

public partial class ReaderViewportHistoryTests
{
    public sealed class Remember : ReaderViewportHistoryTests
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
    }
}
