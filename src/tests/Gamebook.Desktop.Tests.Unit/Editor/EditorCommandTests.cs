using AutoFixture;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Services;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class EditorCommandTests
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
