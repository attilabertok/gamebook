using AutoFixture;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Domain.Characters;
using Gamebook.Testing.Common;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Component.UI.Story;

[Collection(nameof(AvaloniaTestCollection))]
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

    [AvaloniaFact]
    public void Known_aliases_render_the_alias_but_keep_the_character_as_the_accessible_action()
    {
        var fixture = new GamebookFixture();
        var character = fixture.Create<Character>();
        var block = new TextBlock();
        var theme = new FluentTheme();
        var inlines = block.Inlines!;
        var calls = new List<string>();
        CharacterTextRenderer.Append(
            inlines,
            $"@[{character.Name.Value}](the captain)",
            new CharacterPalette([character]),
            calls.Add,
            MentionSyntax.Aliases);

        var button = block.Inlines!.OfType<InlineUIContainer>().Single().Child.Should().BeAssignableTo<Button>().Which;
        button.Content.Should().Be("the captain");
        ControlAutomationPeer.CreatePeerForElement(button)!.GetName().Should().Be(character.Name.Value);
        ToolTip.GetTip(button).Should().Be($"Open character: {character.Name.Value}");
        button.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color.Should()
            .Be(Color.FromRgb(character.Color.R, character.Color.G, character.Color.B));
        var window = new Window { Content = block };
        window.Styles.Add(theme);
        window.Show();
        try
        {
            button.Focus().Should().BeTrue();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Dispatcher.UIThread.RunJobs();
            calls.Should().Equal(character.Name.Value);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Explicit_legacy_syntax_keeps_alias_like_suffix_as_literal_text()
    {
        var fixture = new GamebookFixture();
        var character = fixture.Create<Character>();
        var block = new TextBlock();
        var inlines = block.Inlines!;
        var calls = new List<string>();
        CharacterTextRenderer.Append(
            inlines,
            $"@[{character.Name.Value}](the captain)",
            new CharacterPalette([character]),
            calls.Add,
            MentionSyntax.Legacy);

        var link = inlines.OfType<InlineUIContainer>().Single().Child.Should().BeAssignableTo<Button>().Which;
        link.Content.Should().Be(character.Name.Value);
        inlines.OfType<Run>().Select(run => run.Text).Should().Contain("(the captain)");
        link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        calls.Should().Equal(character.Name.Value);
    }

    [AvaloniaTheory]
    [InlineData("@[Missing](the captain)", "the captain")]
    [InlineData("@[Missing](Missing)", "Missing")]
    public void Unknown_aliased_mentions_are_plain_text_even_with_a_character_callback(string source, string visibleText)
    {
        var block = new TextBlock();
        var inlines = block.Inlines!;
        var calls = new List<string>();
        CharacterTextRenderer.Append(inlines, source, CharacterPalette.Empty, calls.Add, MentionSyntax.Aliases);

        inlines.OfType<InlineUIContainer>().Should().BeEmpty();
        var plainRun = inlines.OfType<Run>().Single(run => run.Text == visibleText);
        plainRun.IsSet(TextElement.ForegroundProperty).Should().BeFalse();
        calls.Should().BeEmpty();
    }
}
