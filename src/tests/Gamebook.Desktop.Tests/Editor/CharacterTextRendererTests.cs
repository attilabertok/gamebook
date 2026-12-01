using AutoFixture;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using FluentAssertions;
using Gamebook.Domain;
using GameBook.Testing.Common;
using Gamebook.UI;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
[Trait("Category", "Component")]
public sealed class CharacterTextRendererTests
{
    [AvaloniaFact]
    public void References_are_readable_and_editor_links_emit_character_intents()
    {
        var fixture = new GamebookFixture();
        var name = fixture.Create<CharacterName>().Value;
        var literalName = fixture.Create<CharacterName>().Value;
        var prefix = fixture.Data.Lorem.Sentence() + " ";
        var suffix = $" @@[{literalName}]";
        var block = new TextBlock();
        var inlines = block.Inlines ??= [];
        var requested = string.Empty;

        CharacterTextRenderer.Append(inlines, prefix + $"@[{name}]" + suffix, requestedName => requested = requestedName);

        var link = inlines.OfType<InlineUIContainer>().Should().ContainSingle().Which.Child.Should().BeAssignableTo<Button>().Which;
        link.Content.Should().Be(name);
        link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        requested.Should().Be(name);
        inlines.OfType<Run>().Select(run => run.Text).Should().Equal(prefix, $" @[{literalName}]");
    }
}
