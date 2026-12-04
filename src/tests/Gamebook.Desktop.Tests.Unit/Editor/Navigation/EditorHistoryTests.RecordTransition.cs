using AutoFixture;
using FluentAssertions;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Navigation;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.Navigation;

public partial class EditorHistoryTests
{
    public sealed class RecordTransition : EditorHistoryTests
    {
        [Fact]
        public void Should_KeepTheOriginWithoutRepeatingSharedEndpoints_When_RecordingTransitions()
        {
            var fixture = new GamebookFixture();
            var first = fixture.Create<EntryId>();
            var second = fixture.Create<EntryId>();
            var third = fixture.Create<EntryId>();
            var initial = EditorHistory<EntryId>.Empty;

            var history = initial.RecordTransition(Option<EntryId>.Some(first), second)
                .RecordTransition(Option<EntryId>.Some(second), third);

            history.Entries.Should().Equal(first, second, third);
            history.Position.Should().Be(history.Entries.Length - 1);
            initial.Entries.Should().BeEmpty();
        }
    }
}
