using Avalonia.Controls.Documents;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.StartingEntry;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Preview;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Component.Editor.Preview;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class SpeakerPreviewTests
{
    private const string Prose = "[Ann]: Hello there.\nNarration line.\n\n[Zed]: Who?";

    [Fact]
    public void CharacterPalette_resolves_case_insensitively_and_returns_null_for_unknown()
    {
        var palette = new CharacterPalette([Character("Ann", NameColor.FromRgb(1, 2, 3))]);

        palette.Resolve("ANN").Should().Be(NameColor.FromRgb(1, 2, 3));
        palette.Resolve("Zed").Should().BeNull();
        palette.Resolve(null).Should().BeNull();
    }

    [Fact]
    public void CreatePreview_exposes_lines_with_resolved_colors()
    {
        var editor = CreateEditor(new FakeGamebookStore());
        editor.Prose = Prose;

        var preview = editor.CreatePreview(new CharacterPalette([Character("ann", NameColor.FromRgb(1, 2, 3))]));

        preview.Lines.Should().HaveCount(2);
        preview.Lines[0].Should().Equal(
            new PreviewLine("Ann", "Hello there.", NameColor.FromRgb(1, 2, 3)),
            new PreviewLine(null, "Narration line.", null));
        preview.Lines[1].Should().Equal(new PreviewLine("Zed", "Who?", null));
    }

    [Fact]
    public async Task CreatePreviewAsync_loads_the_current_characters()
    {
        var store = new FakeGamebookStore();
        store.Characters.Add(Character("Zed", NameColor.FromRgb(9, 8, 7)));
        var editor = CreateEditor(store);
        editor.Prose = Prose;

        var preview = await editor.CreatePreviewAsync(TestContext.Current.CancellationToken);

        preview.Lines[1].Should().ContainSingle().Which.Color.Should().Be(NameColor.FromRgb(9, 8, 7));
        preview.Lines[0][0].Color.Should().BeNull();
    }

    [AvaloniaFact]
    public void Preview_block_renders_the_speaker_run_with_its_color()
    {
        var block = PreviewParagraphRenderer.Create(
        [
            new PreviewLine("Ann", "Hello.", NameColor.FromRgb(1, 2, 3)),
            new PreviewLine("Zed", "Who?", null),
        ],
        CharacterPalette.Empty);

        var runs = block.Inlines!.OfType<Run>().ToList();
        runs.Select(run => run.Text).Should().Equal("[Ann]: ", "Hello.", "[Zed]: ", "Who?");
        runs[0].Foreground.Should().BeOfType<SolidColorBrush>().Which.Color.Should().Be(Color.FromRgb(1, 2, 3));
        runs[2].IsSet(TextElement.ForegroundProperty).Should().BeFalse();
        runs[1].IsSet(TextElement.ForegroundProperty).Should().BeFalse();
        block.Inlines!.OfType<LineBreak>().Should().ContainSingle();
    }

    private static EntryEditorViewModel CreateEditor(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), store);

    private static Character Character(string name, NameColor color) =>
        new(
            CharacterName.Create(name).Match(static value => value, static _ => throw new InvalidOperationException()),
            color);
}
