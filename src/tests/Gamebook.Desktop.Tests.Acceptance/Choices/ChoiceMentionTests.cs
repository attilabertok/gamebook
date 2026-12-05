using AutoFixture;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Application.Reading;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.Preview;
using Gamebook.Testing.Common;
using Gamebook.UI.Story;
using MainWindowViewModel = Gamebook.Desktop.Reading.MainWindowViewModel;

namespace Gamebook.Desktop.Tests.Acceptance.Choices;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ChoiceMentionTests
{
    private readonly Character character;
    private readonly Entry opening;
    private readonly Entry ending;
    private readonly string expectedLabel;

    public ChoiceMentionTests()
    {
        var data = new GamebookFixture();
        character = data.Create<Character>();
        var name = character.Name.Value;
        var unknown = data.Create<CharacterName>().Value;
        var text = $"{name} @[{name}] {name} / @@[{name}] / @[{unknown}] / @";
        expectedLabel = $"{name} {name} {name} / @[{name}] / {unknown} / @";
        ending = data.Create<Entry>();
        opening = data.Create<Entry>() with { Choices = [new Choice(text, ending.Id)] };
    }

    [AvaloniaFact]
    public async Task Reader_renders_mentions_and_follows_the_choice()
    {
        using var fixture = new ReaderFixture(opening, ending);
        fixture.Inject<ICharacterSource>(new FakeCharacterSource(character));
        fixture.Inject<MentionSyntax>(MentionSyntax.Legacy);
        fixture.Store.SetPersistedStart(opening.Id);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.CreateWindow();
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.SizeToContent = SizeToContent.Manual;
            window.Width = 640;
            window.Height = 480;
            window.Show();
            var model = window.DataContext.Should().BeOfType<MainWindowViewModel>().Which;
            model.CurrentChoices.Should().Equal(opening.Choices);
            ReadAndActivateChoice(window);
            var transcript = window.GetVisualDescendants().OfType<StoryTextBlock>().Single(block => block.Item!.IsChoice);
            transcript.Inlines!.Text.Should().Be(expectedLabel);
            model.CurrentReadingFrame.Trail[^1].Id.Should().Be(ending.Id);
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Reader_renders_aliases_in_prose_choices_and_the_selected_transcript()
    {
        var alias = $"@[{character.Name.Value}](the captain)";
        var aliasedOpening = opening with
        {
            Paragraphs = [new Paragraph(alias)],
            Choices = [new Choice($"Visit {alias}", ending.Id)],
        };
        using var fixture = new ReaderFixture(aliasedOpening, ending);
        fixture.Inject<ICharacterSource>(new FakeCharacterSource(character));
        fixture.Inject<MentionSyntax>(MentionSyntax.Aliases);
        fixture.Store.SetPersistedStart(aliasedOpening.Id);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.CreateWindow();
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.SizeToContent = SizeToContent.Manual;
            window.Width = 640;
            window.Height = 480;
            window.Show();
            var model = window.DataContext.Should().BeOfType<MainWindowViewModel>().Which;
            var prose = window.GetVisualDescendants().OfType<StoryTextBlock>()
                .Single(block => !block.Item!.IsChoice && (block.Inlines!.Text ?? string.Empty).Contains("the captain", StringComparison.Ordinal));
            prose.Inlines!.Text.Should().Be("the captain");
            ControlAutomationPeer.CreatePeerForElement(prose)!.GetName()
                .Should().Contain("the captain").And.Contain(character.Name.Value);

            ReadAndActivateChoice(window, expectedLabel: "Visit the captain", visibleMention: "the captain", accessibleContains: "the captain");

            var transcript = window.GetVisualDescendants().OfType<StoryTextBlock>()
                .Single(block => block.Item!.IsChoice);
            transcript.Inlines!.Text.Should().Be("Visit the captain");
            model.CurrentReadingFrame.Trail[^1].Id.Should().Be(ending.Id);
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Reader_keeps_an_inner_mention_literal_when_a_multiline_alias_is_malformed()
    {
        var fixtureData = new GamebookFixture();
        var ivo = fixtureData.Create<Character>();
        var malformed = $"[{character.Name.Value}]: @[{character.Name.Value}](a\n[{ivo.Name.Value}]: @[{ivo.Name.Value}])";
        var entry = opening with { Paragraphs = [new Paragraph(malformed)], Choices = [] };
        using var fixture = new ReaderFixture(entry);
        fixture.Inject<ICharacterSource>(new FakeCharacterSource(character, ivo));
        fixture.Inject<MentionSyntax>(MentionSyntax.Aliases);
        fixture.Store.SetPersistedStart(entry.Id);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.CreateWindow();
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.SizeToContent = SizeToContent.Manual;
            window.Width = 640;
            window.Height = 480;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var paragraph = window.GetVisualDescendants().OfType<StoryTextBlock>()
                .Single(block => !block.Item!.IsChoice && block.Item.Lines.Length == 2);
            var inlines = paragraph.Inlines!;
            inlines.OfType<InlineUIContainer>().Should().BeEmpty();
            inlines.OfType<Run>().Where(run => !string.IsNullOrEmpty(run.Text)).Select(run => run.Text)
                .Should().Equal($"[{character.Name.Value}]: ", $"@[{character.Name.Value}](a", $"[{ivo.Name.Value}]: ", $"@[{ivo.Name.Value}])");
            AutomationProperties.GetName(paragraph).Should().Be(inlines.Text);
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Draft_preview_renders_mentions_and_edits_the_choice_target()
    {
        var owner = new Window();
        var dialog = new EntryPreviewDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var preview = new EntryPreview([], [new PreviewChoice(opening.Choices[0].Text, ending.Id)], [])
            {
                Palette = new CharacterPalette([character]),
                Syntax = MentionSyntax.Legacy,
            };
            var result = dialog.ShowNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            ReadAndActivateChoice(dialog, "Edit target: ");
            (await result.WaitAsync(TestContext.Current.CancellationToken)).Match(
                intent => intent.Should().BeOfType<EditorNavigationIntentBase.EditEntry>().Which.Target,
                () => throw new InvalidOperationException()).Should().Be(ending.Id);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task Draft_preview_opens_the_bracketed_character_from_unsaved_alias_prose()
    {
        var owner = new Window();
        var dialog = new EntryPreviewDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var preview = new EntryPreview([$"Unsaved: @[{character.Name.Value}](the captain)"], [], [])
            {
                Palette = new CharacterPalette([character]),
                Syntax = MentionSyntax.Aliases,
            };
            var result = dialog.ShowNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            var paragraph = dialog.GetVisualDescendants().OfType<TextBlock>()
                .Single(block => block.Inlines?.OfType<InlineUIContainer>().Any() == true);
            var inlines = paragraph.Inlines!;
            inlines.OfType<Run>()
                .Where(run => !string.IsNullOrEmpty(run.Text))
                .Select(run => run.Text)
                .Should().Equal("Unsaved: ");
            var link = inlines.OfType<InlineUIContainer>().Single().Child.Should().BeAssignableTo<Button>().Which;
            link.Content.Should().Be("the captain");
            ControlAutomationPeer.CreatePeerForElement(link)!.GetName().Should().Be(character.Name.Value);
            link.Focus().Should().BeTrue();
            dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Dispatcher.UIThread.RunJobs();
            (await result.WaitAsync(TestContext.Current.CancellationToken)).Match(
                intent => intent.Should().BeOfType<EditorNavigationIntentBase.OpenCharacter>().Which.Name,
                () => throw new InvalidOperationException()).Should().Be(character.Name.Value);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task Draft_preview_keeps_edit_target_action_on_aliased_choices()
    {
        var owner = new Window();
        var dialog = new EntryPreviewDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var preview = new EntryPreview(
                [],
                [new PreviewChoice($"@[{character.Name.Value}](the captain)", ending.Id)],
                [])
            {
                Palette = new CharacterPalette([character]),
                Syntax = MentionSyntax.Aliases,
            };
            var result = dialog.ShowNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            ReadAndActivateChoice(dialog, "Edit target: ", "Edit target: the captain", "the captain", "Edit target: the captain");
            (await result.WaitAsync(TestContext.Current.CancellationToken)).Match(
                intent => intent.Should().BeOfType<EditorNavigationIntentBase.EditEntry>().Which.Target,
                () => throw new InvalidOperationException()).Should().Be(ending.Id);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task Draft_preview_keeps_inner_mentions_literal_across_malformed_alias_lines()
    {
        var fixtureData = new GamebookFixture();
        var ivo = fixtureData.Create<Character>();
        var malformed = $"@[{character.Name.Value}](a\n@[{ivo.Name.Value}])";
        var owner = new Window();
        var dialog = new EntryPreviewDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var preview = new EntryPreview(
                [malformed],
                [],
                [[new PreviewLine(null, $"@[{character.Name.Value}](a", null), new PreviewLine(null, $"@[{ivo.Name.Value}])", null)]])
            {
                Palette = new CharacterPalette([character, ivo]),
                Syntax = MentionSyntax.Aliases,
            };
            var result = dialog.ShowNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();

            var paragraph = dialog.GetVisualDescendants().OfType<TextBlock>()
                .Single(block => block.Inlines?.OfType<LineBreak>().Any() == true);
            var inlines = paragraph.Inlines!;
            inlines.OfType<InlineUIContainer>().Should().BeEmpty();
            inlines.OfType<Run>().Where(run => !string.IsNullOrEmpty(run.Text)).Select(run => run.Text)
                .Should().Equal($"@[{character.Name.Value}](a", $"@[{ivo.Name.Value}])");
            inlines.OfType<Run>().Should().OnlyContain(run => !run.IsSet(TextElement.ForegroundProperty));
            inlines.OfType<LineBreak>().Should().ContainSingle();
            dialog.Close();
            await result.WaitAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task Playtest_renders_mentions_and_follows_the_choice()
    {
        var model = new PlaytestViewModel([opening, ending], new CharacterPalette([character]), MentionSyntax.Legacy);
        await model.StartAsync(opening.Id, TestContext.Current.CancellationToken);
        var owner = new Window();
        var dialog = new PlaytestDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            _ = dialog.ShowNavigationAsync(owner, model, TestContext.Current.CancellationToken);
            ReadAndActivateChoice(dialog);
            model.CurrentEntryId.Should().Be(ending.Id);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task Saved_playtest_opens_the_bracketed_character_from_alias_prose()
    {
        var alias = $"@[{character.Name.Value}](the captain)";
        var aliasedOpening = opening with { Paragraphs = [new Paragraph(alias)] };
        var model = new PlaytestViewModel([aliasedOpening, ending], new CharacterPalette([character]), MentionSyntax.Aliases);
        await model.StartAsync(aliasedOpening.Id, TestContext.Current.CancellationToken);
        var owner = new Window();
        var dialog = new PlaytestDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var result = dialog.ShowNavigationAsync(owner, model, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            var paragraph = dialog.GetVisualDescendants().OfType<TextBlock>()
                .Single(block => block.Inlines?.OfType<InlineUIContainer>().Any() == true);
            var link = paragraph.Inlines!.OfType<InlineUIContainer>().Single().Child.Should().BeAssignableTo<Button>().Which;
            link.Content.Should().Be("the captain");
            ControlAutomationPeer.CreatePeerForElement(link)!.GetName().Should().Be(character.Name.Value);
            var centre = link.TranslatePoint(new Point(link.Bounds.Width / 2, link.Bounds.Height / 2), dialog)!.Value;
            dialog.MouseMove(centre);
            dialog.MouseDown(centre, MouseButton.Left);
            dialog.MouseUp(centre, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            (await result.WaitAsync(TestContext.Current.CancellationToken)).Match(
                intent => intent.Should().BeOfType<EditorNavigationIntentBase.OpenCharacter>().Which.Name,
                () => throw new InvalidOperationException()).Should().Be(character.Name.Value);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task Saved_playtest_keeps_inner_mentions_literal_across_malformed_alias_lines()
    {
        var fixtureData = new GamebookFixture();
        var ivo = fixtureData.Create<Character>();
        var malformed = $"@[{character.Name.Value}](a\n@[{ivo.Name.Value}])";
        var entry = opening with { Paragraphs = [new Paragraph(malformed)], Choices = [] };
        var model = new PlaytestViewModel([entry], new CharacterPalette([character, ivo]), MentionSyntax.Aliases);
        await model.StartAsync(entry.Id, TestContext.Current.CancellationToken);
        var owner = new Window();
        var dialog = new PlaytestDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var result = dialog.ShowNavigationAsync(owner, model, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();

            var paragraph = dialog.GetVisualDescendants().OfType<TextBlock>()
                .Single(block => block.Inlines?.OfType<LineBreak>().Any() == true);
            var inlines = paragraph.Inlines!;
            inlines.OfType<InlineUIContainer>().Should().BeEmpty();
            inlines.OfType<Run>().Where(run => !string.IsNullOrEmpty(run.Text)).Select(run => run.Text)
                .Should().Equal($"@[{character.Name.Value}](a", $"@[{ivo.Name.Value}])");
            inlines.OfType<Run>().Should().OnlyContain(run => !run.IsSet(TextElement.ForegroundProperty));
            inlines.OfType<LineBreak>().Should().ContainSingle();
            dialog.Close();
            await result.WaitAsync(TestContext.Current.CancellationToken);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    [AvaloniaFact]
    public async Task Saved_playtest_follows_an_aliased_choice_branch_by_keyboard()
    {
        var aliasedOpening = opening with
        {
            Choices = [new Choice($"Visit @[{character.Name.Value}](the captain)", ending.Id)],
        };
        var model = new PlaytestViewModel([aliasedOpening, ending], new CharacterPalette([character]), MentionSyntax.Aliases);
        await model.StartAsync(aliasedOpening.Id, TestContext.Current.CancellationToken);
        var owner = new Window();
        var dialog = new PlaytestDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            _ = dialog.ShowNavigationAsync(owner, model, TestContext.Current.CancellationToken);
            ReadAndActivateChoice(dialog, expectedLabel: "Visit the captain", visibleMention: "the captain", accessibleContains: "the captain");
            model.CurrentEntryId.Should().Be(ending.Id);
        }
        finally
        {
            dialog.Close();
            owner.Close();
        }
    }

    private static string AccessibleName(Button button) =>
        ControlAutomationPeer.CreatePeerForElement(button)?.GetName() ?? string.Empty;

    private void ReadAndActivateChoice(
        Window window,
        string prefix = "",
        string? expectedLabel = null,
        string? visibleMention = null,
        string? accessibleContains = null)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        expectedLabel ??= prefix + this.expectedLabel;

        accessibleContains ??= character.Name.Value;
        var choice = window.GetVisualDescendants().OfType<Button>()
            .Should().ContainSingle(button => AccessibleName(button).Contains(accessibleContains, StringComparison.Ordinal)).Which;
        AccessibleName(choice).Should().Be(expectedLabel);

        var label = choice.Content.Should().BeAssignableTo<TextBlock>().Which;
        label.Inlines!.Text.Should().Be(expectedLabel);
        label.Inlines.Should().OnlyContain(inline => inline is Run);
        var mention = label.Inlines.OfType<Run>().Single(run => run.Text == (visibleMention ?? character.Name.Value));
        mention.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color.Should()
            .Be(Color.FromRgb(character.Color.R, character.Color.G, character.Color.B));
        var plain = label.Inlines.OfType<Run>().First();
        mention.BaselineAlignment.Should().Be(plain.BaselineAlignment);
        mention.FontSize.Should().Be(plain.FontSize);

        choice.Focus().Should().BeTrue();
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        Dispatcher.UIThread.RunJobs();
    }
}
