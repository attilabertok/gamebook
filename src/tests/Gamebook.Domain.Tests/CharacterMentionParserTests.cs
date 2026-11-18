using AutoFixture;
using FluentAssertions;
using Gamebook.Domain;
using GameBook.Testing.Common;

namespace Gamebook.Domain.Tests;

public sealed class CharacterMentionParserTests
{
    [Fact]
    public void Explicit_mentions_preserve_multiword_names_and_literal_escapes()
    {
        var fixture = new GamebookFixture();
        var first = fixture.Create<CharacterName>().Value;
        var second = fixture.Create<CharacterName>().Value;
        var prefix = fixture.Data.Lorem.Sentence();
        var email = fixture.Data.Internet.Email();
        var text = $"{prefix} @[{first}] @[{second}] @@[{first}] {email}";

        CharacterMentionParser.Find(text).Select(mention => mention.Name).Should().Equal(first, second);
        CharacterMentionParser.RenderText(text).Should().Be($"{prefix} {first} {second} @[{first}] {email}");
    }

    [Fact]
    public void Rename_changes_only_complete_unescaped_references()
    {
        var fixture = new GamebookFixture();
        var oldName = fixture.Create<CharacterName>().Value;
        var newName = fixture.Create<CharacterName>().Value;
        var text = $"@[{oldName.ToUpperInvariant()}] {oldName} @@[{oldName}] @[";
        var original = text;

        var renamed = CharacterMentionParser.Rename(text, oldName, newName);

        renamed.Text.Should().Be($"@[{newName}] {oldName} @@[{oldName}] @[");
        renamed.Count.Should().Be(1);
        text.Should().Be(original);
    }
}
