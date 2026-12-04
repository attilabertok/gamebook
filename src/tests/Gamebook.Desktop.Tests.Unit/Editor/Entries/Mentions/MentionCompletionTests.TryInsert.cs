using AutoFixture;
using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Entries.Mentions;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.Entries.Mentions;

public partial class MentionCompletionTests
{
    public sealed class TryInsert : MentionCompletionTests
    {
        [Fact]
        public void Should_RejectStaleMentionCompletion_When_TheCaretMoves()
        {
            var fixture = new GamebookFixture();
            var name = fixture.Create<CharacterName>().Value;
            var text = "@" + name;
            var span = MentionCompletion.Find(text, text.Length).Match(value => value, () => throw new InvalidOperationException());
            var moved = new MentionEditorSnapshot(text, CaretIndex: 0, SelectionStart: 0, SelectionEnd: 0, Composition: TextCompositionState.Committed);

            MentionCompletion.TryInsert(moved, span, name).Match(_ => true, () => false).Should().BeFalse();
        }
    }
}
