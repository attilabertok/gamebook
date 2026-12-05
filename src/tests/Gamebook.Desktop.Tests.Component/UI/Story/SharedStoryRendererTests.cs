using AutoFixture;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using FluentAssertions;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Domain.Characters;
using Gamebook.Testing.Common;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Component.UI.Story;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class SharedStoryRendererTests
{
    [AvaloniaFact]
    public void Reader_story_exposes_rendered_speaker_and_mention_text_to_accessibility()
    {
        var fixture = new GamebookFixture();
        var speaker = fixture.Create<Character>();
        var mentioned = fixture.Create<Character>();
        var text = fixture.Data.Lorem.Sentence() + $" @[{mentioned.Name.Value}]";
        var block = new StoryTextBlock
        {
            Item = new StoryItemViewModel(false, [new StoryLineViewModel(speaker.Name.Value, text, speaker.Color)])
            {
                Palette = new CharacterPalette([speaker, mentioned]),
            },
        };
        var peer = ControlAutomationPeer.CreatePeerForElement(block)!;
        peer.GetName().Should().Contain(speaker.Name.Value).And.Contain(mentioned.Name.Value).And.NotContain("@[");
    }

    [AvaloniaFact]
    public void Reader_story_accessibility_identifies_a_known_alias_target()
    {
        var fixture = new GamebookFixture();
        var character = fixture.Create<Character>();
        var block = new StoryTextBlock
        {
            Item = new StoryItemViewModel(false, [new StoryLineViewModel(null, $"@[{character.Name.Value}](the captain)", null)])
            {
                Palette = new CharacterPalette([character]),
                Syntax = MentionSyntax.Aliases,
            },
        };

        block.Inlines!.Text.Should().Be("the captain");
        AutomationProperties.GetName(block).Should().Contain(character.Name.Value);
        ControlAutomationPeer.CreatePeerForElement(block)!.GetName()
            .Should().Contain("the captain").And.Contain(character.Name.Value);
    }

    [AvaloniaFact]
    public void Reader_keeps_an_inner_mention_literal_when_its_paragraph_alias_is_malformed()
    {
        var fixture = new GamebookFixture();
        var mira = fixture.Create<Character>();
        var ivo = fixture.Create<Character>();
        var block = new StoryTextBlock
        {
            Item = new StoryItemViewModel(
                false,
                [
                    new StoryLineViewModel(mira.Name.Value, $"@[{mira.Name.Value}](a", mira.Color),
                    new StoryLineViewModel(ivo.Name.Value, $"@[{ivo.Name.Value}])", ivo.Color),
                ])
            {
                Palette = new CharacterPalette([mira, ivo]),
                Syntax = MentionSyntax.Aliases,
            },
        };
        var inlines = block.Inlines!;
        var runs = inlines.OfType<Run>().Where(run => !string.IsNullOrEmpty(run.Text)).ToArray();

        runs.Select(run => run.Text).Should().Equal(
            $"[{mira.Name.Value}]: ",
            $"@[{mira.Name.Value}](a",
            $"[{ivo.Name.Value}]: ",
            $"@[{ivo.Name.Value}])");
        runs.Where(run => run.Text!.Contains("](", StringComparison.Ordinal) || run.Text!.Contains("])", StringComparison.Ordinal))
            .Should().OnlyContain(run => !run.IsSet(TextElement.ForegroundProperty));
        inlines.OfType<LineBreak>().Should().ContainSingle();
        AutomationProperties.GetName(block).Should().Be(inlines.Text);
    }

    [AvaloniaTheory]
    [InlineData("李 Éva")]
    [InlineData("Renée del Río")]
    public void Unicode_multiword_names_resolve_the_saved_colour_case_insensitively(string name)
    {
        var fixture = new GamebookFixture();
        var characterName = CharacterName.Create(name).Match(value => value, error => throw new InvalidOperationException(error.Message));
        var character = new Character(characterName, fixture.Create<NameColor>());
        var block = new TextBlock();
        CharacterTextRenderer.Append(block.Inlines!, $"@[{name.ToUpperInvariant()}]", new CharacterPalette([character]));
        block.Inlines!.OfType<Run>().Single(run => run.Text == name.ToUpperInvariant()).Foreground.Should()
            .BeOfType<SolidColorBrush>().Which.Color.Should().Be(Color.FromRgb(character.Color.R, character.Color.G, character.Color.B));
    }

    [AvaloniaFact]
    public void Each_mention_uses_its_own_character_colour_within_another_speakers_dialogue()
    {
        var fixture = new GamebookFixture();
        var speaker = fixture.Create<Character>();
        var mentioned = fixture.CreateMany<Character>(2).ToArray();
        var palette = new CharacterPalette([speaker, .. mentioned]);
        var block = new TextBlock();
        var inlines = block.Inlines ??= [];
        StoryParagraphRenderer.Append(
            inlines,
            [new StoryLinePresentation(speaker.Name.Value, $"@[{mentioned[0].Name.Value}] @[{mentioned[1].Name.Value}]", speaker.Color)],
            palette);

        foreach (var character in mentioned.Prepend(speaker))
        {
            var run = inlines.OfType<Run>().Single(item => item.Text!.Contains(character.Name.Value, StringComparison.Ordinal));
            run.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color.Should()
                .Be(Color.FromRgb(character.Color.R, character.Color.G, character.Color.B));
        }

        inlines.OfType<Run>().Where(run => string.IsNullOrWhiteSpace(run.Text))
            .Should().OnlyContain(run => !run.IsSet(TextElement.ForegroundProperty));
    }

    [AvaloniaFact]
    public void Interactive_mentions_use_the_saved_colour_and_invoke_the_character_callback_once()
    {
        var fixture = new GamebookFixture();
        var character = fixture.Create<Character>();
        var palette = new CharacterPalette([character]);
        var block = new TextBlock();
        var calls = new List<string>();
        CharacterTextRenderer.Append(block.Inlines!, $"@[{character.Name.Value.ToUpperInvariant()}]", palette, calls.Add);
        var link = block.Inlines!.OfType<InlineUIContainer>().Single().Child.Should().BeAssignableTo<Button>().Which;
        link.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color.Should()
            .Be(Color.FromRgb(character.Color.R, character.Color.G, character.Color.B));
        link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        calls.Should().Equal(character.Name.Value.ToUpperInvariant());
    }

    [AvaloniaFact]
    public void Unknown_names_and_escaped_mentions_remain_readable_without_an_explicit_colour()
    {
        var fixture = new GamebookFixture();
        var character = fixture.Create<Character>();
        var unknown = fixture.Create<CharacterName>().Value;
        var block = new TextBlock();
        CharacterTextRenderer.Append(block.Inlines!, $"@@[{character.Name.Value}] @[{unknown}]", new CharacterPalette([character]));
        string.Concat(block.Inlines!.OfType<Run>().Select(run => run.Text)).Should().Be($"@[{character.Name.Value}] {unknown}");
        block.Inlines!.OfType<Run>().Should().OnlyContain(run => !run.IsSet(TextElement.ForegroundProperty));
    }
}
