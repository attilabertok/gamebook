using AutoFixture;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;
using GameBook.Testing.Common;

namespace Gamebook.Desktop.Tests.Editor;

[Trait("Category", "Unit")]
public sealed class MentionCompletionTests
{
    [Fact]
    public void Completion_inserts_a_multiword_reference_without_changing_surrounding_text()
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
    public void A_completion_cannot_replace_an_old_query_after_the_caret_moves()
    {
        var fixture = new GamebookFixture();
        var name = fixture.Create<CharacterName>().Value;
        var text = "@" + name;
        var span = MentionCompletion.Find(text, text.Length).Match(value => value, () => throw new InvalidOperationException());
        var moved = new MentionEditorSnapshot(text, CaretIndex: 0, SelectionStart: 0, SelectionEnd: 0, Composition: TextCompositionState.Committed);

        MentionCompletion.TryInsert(moved, span, name).Match(_ => true, () => false).Should().BeFalse();
    }

    [Fact]
    public void Composition_and_active_selections_suppress_completion()
    {
        var fixture = new GamebookFixture();
        var text = "@" + fixture.Create<CharacterName>().Value;
        var composing = new MentionEditorSnapshot(text, text.Length, text.Length, text.Length, TextCompositionState.Preedit);
        var selected = composing with { Composition = TextCompositionState.Committed, SelectionStart = 0 };

        MentionCompletion.Find(composing).Match(_ => true, () => false).Should().BeFalse();
        MentionCompletion.Find(selected).Match(_ => true, () => false).Should().BeFalse();
    }

    [Fact]
    public void Existing_tokens_and_email_addresses_do_not_trigger_completion()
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
