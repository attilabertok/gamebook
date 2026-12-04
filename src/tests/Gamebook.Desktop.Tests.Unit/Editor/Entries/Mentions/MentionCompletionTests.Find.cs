using AutoFixture;
using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Entries.Mentions;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Unit.Editor.Entries.Mentions;

public partial class MentionCompletionTests
{
    public sealed class Find : MentionCompletionTests
    {
        [Fact]
        public void Should_SuppressMentionCompletion_When_TextCompositionOrSelectionIsActive()
        {
            var fixture = new GamebookFixture();
            var text = "@" + fixture.Create<CharacterName>().Value;
            var composing = new MentionEditorSnapshot(text, text.Length, text.Length, text.Length, TextCompositionState.Preedit);
            var selected = composing with { Composition = TextCompositionState.Committed, SelectionStart = 0 };

            MentionCompletion.Find(composing).Match(_ => true, () => false).Should().BeFalse();
            MentionCompletion.Find(selected).Match(_ => true, () => false).Should().BeFalse();
        }

        [Fact]
        public void Should_IgnoreExistingMentionTokensAndEmailAddresses()
        {
            var fixture = new GamebookFixture();
            var name = fixture.Create<CharacterName>().Value;
            string[] texts = [fixture.Data.Internet.Email(), $"@@[{name}]", $"@[{name}]"];

            foreach (var text in texts)
            {
                MentionCompletion.Find(text, text.Length).Match(_ => true, () => false).Should().BeFalse();
            }
        }
    }
}
