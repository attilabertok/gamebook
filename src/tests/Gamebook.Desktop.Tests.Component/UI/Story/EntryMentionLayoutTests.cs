using AutoFixture;
using Avalonia;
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
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.Preview;
using Gamebook.Testing.Common;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Component.UI.Story;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EntryMentionLayoutTests
{
    private readonly GamebookFixture fixture = new();
    private readonly Character character;
    private readonly string text;

    public EntryMentionLayoutTests()
    {
        character = fixture.Create<Character>();
        var name = character.Name.Value;
        text = $"{name}  @[{name}]  {name}";
    }

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public async Task Draft_mention_aligns_with_prose_and_opens_the_character_by_keyboard(double scale)
    {
        var owner = new Window();
        var dialog = new EntryPreviewDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var preview = new EntryPreview([text], [], []) { Palette = new CharacterPalette([character]) };
            var result = dialog.ShowNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            var link = VerifyLayout(dialog, scale);
            link.Focus().Should().BeTrue();
            dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Dispatcher.UIThread.RunJobs();
            dialog.IsVisible.Should().BeFalse("activating the mention closes the preview");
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

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public async Task Draft_alias_aligns_with_prose_and_opens_its_target_by_keyboard(double scale)
    {
        var owner = new Window();
        var dialog = new EntryPreviewDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var aliasText = $"{character.Name.Value}  @[{character.Name.Value}](the captain)  {character.Name.Value}";
            var preview = new EntryPreview([aliasText], [], [])
            {
                Palette = new CharacterPalette([character]),
                Syntax = MentionSyntax.Aliases,
            };
            var result = dialog.ShowNavigationAsync(owner, preview, TestContext.Current.CancellationToken);
            var link = VerifyLayout(dialog, scale, "the captain");
            link.Focus().Should().BeTrue();
            dialog.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            dialog.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            Dispatcher.UIThread.RunJobs();
            dialog.IsVisible.Should().BeFalse("activating the alias closes the preview");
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

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public async Task Playtest_mention_aligns_with_prose_and_opens_the_character_by_pointer(double scale)
    {
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph(text)], Choices = [] };
        var model = new PlaytestViewModel([entry], new CharacterPalette([character]));
        await model.StartAsync(entry.Id, TestContext.Current.CancellationToken);
        var owner = new Window();
        var dialog = new PlaytestDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var result = dialog.ShowNavigationAsync(owner, model, TestContext.Current.CancellationToken);
            var link = VerifyLayout(dialog, scale);
            var centre = link.TranslatePoint(new Point(link.Bounds.Width / 2, link.Bounds.Height / 2), dialog)!.Value;
            dialog.MouseMove(centre);
            dialog.MouseDown(centre, MouseButton.Left);
            dialog.MouseUp(centre, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            dialog.IsVisible.Should().BeFalse("clicking the mention closes the playtest");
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

    [AvaloniaTheory]
    [InlineData(1.0)]
    [InlineData(1.5)]
    public async Task Playtest_alias_aligns_with_prose_and_opens_its_target_by_pointer(double scale)
    {
        var aliasText = $"{character.Name.Value}  @[{character.Name.Value}](the captain)  {character.Name.Value}";
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph(aliasText)], Choices = [] };
        var model = new PlaytestViewModel([entry], new CharacterPalette([character]), MentionSyntax.Aliases);
        await model.StartAsync(entry.Id, TestContext.Current.CancellationToken);
        var owner = new Window();
        var dialog = new PlaytestDialog();
        dialog.Styles.Add(new FluentTheme());
        owner.Show();
        try
        {
            var result = dialog.ShowNavigationAsync(owner, model, TestContext.Current.CancellationToken);
            var link = VerifyLayout(dialog, scale, "the captain");
            var centre = link.TranslatePoint(new Point(link.Bounds.Width / 2, link.Bounds.Height / 2), dialog)!.Value;
            dialog.MouseMove(centre);
            dialog.MouseDown(centre, MouseButton.Left);
            dialog.MouseUp(centre, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            dialog.IsVisible.Should().BeFalse("clicking the alias closes the playtest");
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

    private static void AssertAligned(TextBlock paragraph, TextBlock label, Window window, int mentionIndex)
    {
        var lines = paragraph.TextLayout.TextLines;
        var line = lines.Single(candidate => candidate.FirstTextSourceIndex <= mentionIndex
            && mentionIndex < candidate.FirstTextSourceIndex + candidate.Length);
        var lineTop = lines.TakeWhile(candidate => candidate != line).Sum(candidate => candidate.Height);
        var proseBaseline = paragraph.TranslatePoint(new Point(0, lineTop + line.Baseline), window)!.Value.Y;
        var nameBaseline = label.TranslatePoint(new Point(0, label.TextLayout.TextLines[0].Baseline), window)!.Value.Y;
        var differenceInPixels = Math.Abs(proseBaseline - nameBaseline) * window.RenderScaling;
        differenceInPixels.Should().BeLessThanOrEqualTo(1, "the name should sit on its own line's baseline");
        label.FontSize.Should().Be(paragraph.FontSize);
        label.FontFamily.Should().Be(paragraph.FontFamily);
    }

    private Button VerifyLayout(Window window, double scale, string? expectedDisplayText = null)
    {
        window.SetRenderScaling(scale);
        window.SizeToContent = SizeToContent.WidthAndHeight;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var paragraph = window.GetVisualDescendants().OfType<TextBlock>()
            .Single(block => block.Inlines?.OfType<InlineUIContainer>().Any() == true);
        var link = paragraph.GetVisualDescendants().OfType<Button>().Single();
        var label = link.GetVisualDescendants().OfType<TextBlock>().Single();
        var paragraphInlines = paragraph.Inlines!;
        var mention = paragraphInlines.OfType<InlineUIContainer>().Single();
        var displayText = expectedDisplayText ?? character.Name.Value;
        var mentionIndex = paragraphInlines.TakeWhile(inline => inline != mention)
            .OfType<Run>()
            .Sum(run => run.Text?.Length ?? 0);
        paragraph.TextLayout.TextLines.Should().ContainSingle();
        AssertAligned(paragraph, label, window, mentionIndex);

        paragraph.FontSize *= 1.5;
        paragraph.MaxWidth = link.Bounds.Width * 2;
        window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
        paragraph.TextLayout.TextLines.Count.Should().BeGreaterThan(1);
        AssertAligned(paragraph, label, window, mentionIndex);
        ControlAutomationPeer.CreatePeerForElement(link)!.GetName().Should().Be(character.Name.Value);
        label.Text.Should().Be(displayText);
        label.Foreground.Should().BeAssignableTo<ISolidColorBrush>().Which.Color.Should()
            .Be(Color.FromRgb(character.Color.R, character.Color.G, character.Color.B));
        return link;
    }
}
