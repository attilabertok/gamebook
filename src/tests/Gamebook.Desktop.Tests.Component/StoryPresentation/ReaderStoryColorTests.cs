using System.Collections.Immutable;
using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FluentAssertions;
using Gamebook.Application.Reading;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.StartingEntry;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Desktop.Testing.Common.StartingEntry;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Tests.Component.StoryPresentation;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderStoryColorTests
{
    private static readonly NameColor AnnColor = NameColor.FromRgb(1, 2, 3);

    [Fact]
    public async Task Story_resolves_known_speaker_color_and_leaves_unknown_speaker_uncolored()
    {
        var viewModel = await StartAsync(CreateEntry("1", ["[ann]: Hi.\n[Zed]: Who?\nNarration"]), Character("Ann", AnnColor));

        var lines = viewModel.Story[0].Lines;

        lines.Should().Equal(
            new StoryLineViewModel("ann", "Hi.", AnnColor),
            new StoryLineViewModel("Zed", "Who?", null),
            new StoryLineViewModel(null, "Narration", null));
    }

    [Fact]
    public async Task Story_keeps_choices_and_spacers_plain()
    {
        var viewModel = await StartAsync(
            CreateEntry("1", ["[Ann]: Hi."], "2"),
            CreateEntry("2", ["End."]),
            Character("Ann", AnnColor));
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);

        viewModel.Story.Select(item => item.IsChoice).Should().Equal(false, false, true, false, false);
        viewModel.Story[1].Lines.Should().Equal(new StoryLineViewModel(null, Paragraph.Empty.Text, null));
        viewModel.Story[2].Lines.Should().Equal(new StoryLineViewModel(null, "Choose 2", null));
    }

    [Fact]
    public async Task Story_colors_survive_back_and_forward()
    {
        var viewModel = await StartAsync(
            CreateEntry("1", ["[Ann]: Hi."], "2"),
            CreateEntry("2", ["[Ann]: Bye."]),
            Character("Ann", AnnColor));
        await viewModel.FollowChoiceAsync(viewModel.CurrentChoices[0], TestContext.Current.CancellationToken);
        var full = viewModel.Story;

        await viewModel.GoBackAsync(TestContext.Current.CancellationToken);
        viewModel.Story[0].Lines.Should().Equal(new StoryLineViewModel("Ann", "Hi.", AnnColor));

        await viewModel.GoForwardAsync(TestContext.Current.CancellationToken);
        viewModel.Story.Select(item => item.Lines).Should().BeEquivalentTo(full.Select(item => item.Lines));
    }

    [Fact]
    public async Task Failing_character_source_falls_back_to_empty_palette_and_reading_works()
    {
        var failing = new FakeCharacterSource(
            () => Result<ImmutableArray<Character>, ReaderErrorBase>.Failure(new DatabaseFailure("boom")));
        var viewModel = await StartAsync(CreateEntry("1", ["[Ann]: Hi."]), failing);

        viewModel.HasStarted.Should().BeTrue();
        viewModel.Story[0].Lines.Should().Equal(new StoryLineViewModel("Ann", "Hi.", null));
    }

    [Fact]
    public async Task Throwing_character_source_falls_back_to_empty_palette()
    {
        var throwing = new FakeCharacterSource(() => throw new InvalidOperationException("boom"));
        var viewModel = await StartAsync(CreateEntry("1", ["[Ann]: Hi."]), throwing);

        viewModel.Story[0].Lines[0].Color.Should().BeNull();
    }

    [Fact]
    public async Task Restart_reloads_the_palette()
    {
        var current = new[] { Character("Ann", AnnColor) };
        var source = new FakeCharacterSource(() => Result<ImmutableArray<Character>, ReaderErrorBase>.Success([.. current]));
        var viewModel = await StartAsync(CreateEntry("1", ["[Ann]: Hi."]), source);
        viewModel.Story[0].Lines[0].Color.Should().Be(AnnColor);

        current[0] = Character("Ann", NameColor.FromRgb(9, 9, 9));
        await viewModel.RestartAsync(TestContext.Current.CancellationToken);

        viewModel.Story[0].Lines[0].Color.Should().Be(NameColor.FromRgb(9, 9, 9));
    }

    [AvaloniaFact]
    public void StoryTextBlock_renders_colored_speaker_run_and_plain_text()
    {
        var item = new StoryItemViewModel(
            false,
            [new StoryLineViewModel("Ann", "Hi.", AnnColor), new StoryLineViewModel(null, "Narration", null)]);

        var block = new StoryTextBlock { Item = item };

        var inlines = block.Inlines!.ToList();
        inlines.Should().HaveCount(4);
        var speaker = inlines[0].Should().BeOfType<Run>().Subject;
        speaker.Text.Should().Be("[Ann]: ");
        speaker.Foreground.Should().BeOfType<SolidColorBrush>().Which.Color.Should().Be(Color.FromRgb(1, 2, 3));
        inlines[1].Should().BeOfType<Run>().Which.Text.Should().Be("Hi.");
        inlines[2].Should().BeOfType<LineBreak>();
        inlines[3].Should().BeOfType<Run>().Which.Text.Should().Be("Narration");
    }

    [AvaloniaFact]
    public void StoryTextBlock_leaves_unknown_speaker_with_default_foreground()
    {
        var block = new StoryTextBlock { Item = new StoryItemViewModel(false, [new StoryLineViewModel("Zed", "Who?", null)]) };

        block.Inlines!.OfType<Run>().First().IsSet(TextElement.ForegroundProperty).Should().BeFalse();
    }

    [AvaloniaFact]
    public void MainWindow_loads_its_story_template()
    {
        var window = new MainWindow();

        window.DataContext.Should().BeOfType<MainWindowViewModel>().Which.Story.Should().BeEmpty();
    }

    private static Character Character(string name, NameColor color) =>
        new(CharacterName.Create(name).Match(static value => value, static error => throw new InvalidOperationException(error.ToString())), color);

    private static Task<MainWindowViewModel> StartAsync(Entry entry, Character character) =>
        StartAsync([entry], new FakeCharacterSource(character));

    private static Task<MainWindowViewModel> StartAsync(Entry entry, FakeCharacterSource characters) =>
        StartAsync([entry], characters);

    private static Task<MainWindowViewModel> StartAsync(Entry first, Entry second, Character character) =>
        StartAsync([first, second], new FakeCharacterSource(character));

    private static async Task<MainWindowViewModel> StartAsync(Entry[] entries, FakeCharacterSource characters)
    {
        var source = new FakeEntrySource(entries);
        var viewModel = new MainWindowViewModel(
            new ReaderController(source),
            new ReaderStartupWorkflow(source, new FakeStartEntryStore(Option<EntryId>.None()), NullLoggerFactory.Instance),
            characters,
            new BusyStateCapabilityFactory(NullLoggerFactory.Instance));
        await viewModel.InitializeAsync(entries[0].Id, TestContext.Current.CancellationToken);
        return viewModel;
    }

    private static Entry CreateEntry(string code, string[] paragraphs, params string[] targets) =>
        new(
            CreateEntryId(code),
            [.. paragraphs.Select(text => new Paragraph(text))],
            [.. targets.Select(target => new Choice($"Choose {target}", CreateEntryId(target)))]);

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("Act 1"), new ChapterId("Chapter 1"), new SceneId("Scene 1"), new EntryCode(code));
}
