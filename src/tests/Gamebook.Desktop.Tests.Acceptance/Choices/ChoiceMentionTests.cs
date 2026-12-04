using AutoFixture;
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
    public async Task Playtest_renders_mentions_and_follows_the_choice()
    {
        var model = new PlaytestViewModel([opening, ending], new CharacterPalette([character]));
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

    private static string AccessibleName(Button button) =>
        ControlAutomationPeer.CreatePeerForElement(button)?.GetName() ?? string.Empty;

    private void ReadAndActivateChoice(Window window, string prefix = "")
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var choice = window.GetVisualDescendants().OfType<Button>()
            .Should().ContainSingle(button => AccessibleName(button).Contains(character.Name.Value)).Which;
        AccessibleName(choice).Should().Be(prefix + expectedLabel);

        var label = choice.Content.Should().BeAssignableTo<TextBlock>().Which;
        label.Inlines!.Text.Should().Be(prefix + expectedLabel);
        label.Inlines.Should().OnlyContain(inline => inline is Run);
        var mention = label.Inlines.OfType<Run>().Single(run => run.Text == character.Name.Value);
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
