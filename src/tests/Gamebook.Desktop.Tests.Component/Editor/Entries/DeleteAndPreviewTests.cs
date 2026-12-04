using FluentAssertions;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Editor.Workspace;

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
        editor.Prose = "First unsaved paragraph.\n\nSecond unsaved paragraph.";
        var choice = editor.AddChoice();
        choice.Text = "Open the door";
        editor.SetChoiceTarget(choice, target.Id);

        var preview = editor.CreatePreview();

        preview.Paragraphs.Should().Equal(["First unsaved paragraph.", "Second unsaved paragraph."]);
        var previewChoice = preview.Choices.Should().ContainSingle().Which;
        previewChoice.Text.Should().Be("Open the door");
        previewChoice.Target.Should().Be(target.Id);
        editor.IsDirty.Should().BeTrue();
    }
}
