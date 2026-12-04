using AutoFixture;
using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.Navigation;

public partial class EditorHistoryTests
{
    public sealed class Record : EditorHistoryTests
    {
        [Fact]
        public void Should_DiscardForwardEntriesAndPreserveEarlierHistory_When_RecordingANewBranch()
        {
            var fixture = new GamebookFixture();
            var first = fixture.Create<EntryId>();
            var second = fixture.Create<EntryId>();
            var third = fixture.Create<EntryId>();
            var initial = EditorHistory<EntryId>.Empty;
            var history = initial.Record(first).Record(second);
            history.CanGoBack.Should().BeTrue();
            history.CanGoForward.Should().BeFalse();
            var back = history.At(0);
            back.CanGoForward.Should().BeTrue();
            var branch = back.Record(third);
            branch.Entries.Should().Equal(first, third);
            branch.CanGoForward.Should().BeFalse();
            initial.Entries.Should().BeEmpty();
            history.Entries.Should().Equal(first, second);
        }
    }
}
