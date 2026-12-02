using AutoFixture;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class MentionCompletionTests
{
    [Fact]
    public void Should_ReplaceOnlyTheMentionQuery_When_InsertingAMultiwordName()
    {
        var fixture = new GamebookFixture();
        var query = fixture.Data.Name.FirstName();
        var name = query + " " + fixture.Data.Name.LastName();
        var prefix = fixture.Data.Lorem.Word() + " ";
        var suffix = " " + fixture.Data.Lorem.Sentence();
        var text = prefix + "@" + query + suffix;
        var caret = prefix.Length + "@".Length + query.Length;
        var span = MentionCompletion.Find(text, caret).Match(value => value, () => throw new InvalidOperationException());

        var inserted = MentionCompletion.Insert(text, span, name);

        span.Query.Should().Be(query);
        inserted.Text.Should().Be(prefix + $"@[{name}]" + suffix);
        inserted.CaretIndex.Should().Be(prefix.Length + $"@[{name}]".Length);
    }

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
