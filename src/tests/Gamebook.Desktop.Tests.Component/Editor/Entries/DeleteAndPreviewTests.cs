using FluentAssertions;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Preview;
using Gamebook.Editor.Workspace;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Component.Editor.Entries;

public sealed class DeleteAndPreviewTests
{
    [Fact]
    public async Task DeleteAsync_removes_an_unreferenced_current_entry()
    {
        var entry = EditorTestSupport.CreateEntry("2A", "Delete me.");
        var store = new FakeGamebookStore(entry);
        var editor = EditorTestSupport.CreateEditor(store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await window.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        result.Match(static _ => true, static _ => false).Should().BeTrue();
        store.DeletedEntries.Should().Equal([entry.Id]);
        EditorTestSupport.AssertFailure(await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Should().BeOfType<EntryDoesNotExist>();
    }

    [Fact]
    public async Task DeleteAsync_blocks_the_configured_start_entry()
    {
        var start = EditorTestSupport.CreateEntry("2A", "Start.");
        var store = new FakeGamebookStore(start)
        {
            ConfiguredStartEntryId = start.Id,
        };
        var editor = EditorTestSupport.CreateEditor(store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await window.SelectEntryAsync(start.Id, TestContext.Current.CancellationToken);

        var result = await editor.DeleteAsync(TestContext.Current.CancellationToken);

        EditorTestSupport.AssertFailure(result).Should().BeOfType<EntryIsConfiguredStart>().Which.Id.Should().Be(start.Id);
        store.DeletedEntries.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePreview_uses_the_current_unsaved_paragraphs_and_choices()
    {
        var target = EditorTestSupport.CreateEntry("2B", "Target.");
        var source = EditorTestSupport.CreateEntry("2A", "Saved.");
        var store = new FakeGamebookStore(source, target);
        var editor = EditorTestSupport.CreateEditor(store);
        var window = new MainWindowViewModel(store, editor, EditorTestSupport.CreateCharacters(editor));
        await window.SelectEntryAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = "[Ann]: Hello\n\n[Unknown]: Hi";
        var choice = editor.AddChoice();
        choice.Text = "Open the door";
        editor.SetChoiceTarget(choice, target.Id);
        editor.AddChoice().Text = "Stay";
        var color = NameColor.FromRgb(1, 2, 3);
        var palette = new CharacterPalette([CreateCharacter("Ann", color)]);

        var preview = editor.CreatePreview(palette);

        preview.Paragraphs.Should().Equal("[Ann]: Hello", "[Unknown]: Hi");
        preview.Choices.Should().Equal(new PreviewChoice("Open the door", target.Id), new PreviewChoice("Stay", null));
        preview.Lines.Should().HaveCount(2);
        preview.Lines[0].Should().Equal(new PreviewLine("Ann", "Hello", color));
        preview.Lines[1].Should().Equal(new PreviewLine("Unknown", "Hi", null));
        preview.Palette.Should().BeSameAs(palette);
        editor.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task CreatePreview_uses_empty_palette_and_has_no_paragraphs_for_empty_prose()
    {
        var source = EditorTestSupport.CreateEntry("2A", "Saved.");
        var store = new FakeGamebookStore(source);
        var editor = EditorTestSupport.CreateEditor(store);
        await editor.LoadAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = string.Empty;

        var defaultPreview = editor.CreatePreview();
        var nullPreview = editor.CreatePreview(null);

        defaultPreview.Palette.Should().BeSameAs(CharacterPalette.Empty);
        nullPreview.Palette.Should().BeSameAs(CharacterPalette.Empty);
        defaultPreview.Paragraphs.Should().BeEmpty();
        defaultPreview.Lines.Should().BeEmpty();
        nullPreview.Paragraphs.Should().BeEmpty();
        nullPreview.Lines.Should().BeEmpty();
        editor.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task CreatePreviewAsync_reads_the_draft_after_loading_characters()
    {
        var source = EditorTestSupport.CreateEntry("2A", "Saved.");
        var store = new FakeGamebookStore(source);
        var color = NameColor.FromRgb(1, 2, 3);
        store.Characters.Add(CreateCharacter("Ann", color));
        var editor = EditorTestSupport.CreateEditor(store);
        await editor.LoadAsync(source.Id, TestContext.Current.CancellationToken);
        editor.Prose = "Before";
        editor.AddChoice().Text = "Before choice";
        store.DelayCharactersLoad();

        var pendingPreview = editor.CreatePreviewAsync(TestContext.Current.CancellationToken);
        await store.WaitForDelayedCharactersLoadToStartAsync(TestContext.Current.CancellationToken);
        editor.Prose = "[Ann]: Later";
        editor.Choices[0].Text = "Later choice";
        editor.AddChoice().Text = "Second choice";
        store.ReleaseDelayedCharactersLoad();
        var preview = await pendingPreview;

        preview.Paragraphs.Should().Equal("[Ann]: Later");
        preview.Choices.Should().Equal(new PreviewChoice("Later choice", null), new PreviewChoice("Second choice", null));
        preview.Lines.Should().ContainSingle().Which.Should().Equal(new PreviewLine("Ann", "Later", color));
        preview.Palette.Resolve("Ann").Should().Be(color);
        editor.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task CreatePreviewAsync_propagates_expected_character_load_failure()
    {
        var store = new FakeGamebookStore { LoadCharactersFailure = new EditorDatabaseFailure("character load failed") };
        var editor = EditorTestSupport.CreateEditor(store);

        var action = () => editor.CreatePreviewAsync(TestContext.Current.CancellationToken);

        await action.Should().ThrowExactlyAsync<InvalidOperationException>().WithMessage("character load failed");
    }

    private static Character CreateCharacter(string name, NameColor color) =>
        new(CharacterName.Create(name).Match(static value => value, static _ => throw new InvalidOperationException()), color);
}
