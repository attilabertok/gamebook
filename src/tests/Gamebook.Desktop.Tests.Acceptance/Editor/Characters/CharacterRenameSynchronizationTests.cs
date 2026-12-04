using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.Dialogs;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Workspace;

namespace Gamebook.Desktop.Tests.Acceptance.Editor.Characters;

public sealed class CharacterRenameSynchronizationTests
{
    [Theory]
    [InlineData(DraftState.Clean)]
    [InlineData(DraftState.Unsaved)]
    public async Task Rename_updates_the_open_draft_its_baseline_and_saved_search_without_losing_edits(DraftState initialState)
    {
        var fixture = new EditorFixture(dialogs: new RecordingDialogService { Answer = true });
        var character = fixture.Create<Character>();
        var renamed = fixture.Create<CharacterName>();
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph($"[{character.Name.Value}]: @[{character.Name.Value}]")] };
        fixture.Store.Characters.Add(character);
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.RefreshTreeAsync(TestContext.Current.CancellationToken);
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        await model.Characters.RefreshAsync(TestContext.Current.CancellationToken);
        var suffix = initialState == DraftState.Unsaved ? fixture.Create<Paragraph>().Text : string.Empty;
        model.EntryEditor.Prose += suffix;

        (await model.Characters.RenameAsync(model.Characters.Items.Single(), renamed.Value, TestContext.Current.CancellationToken)).Should().BeTrue();

        model.EntryEditor.Prose.Should().Be($"[{renamed.Value}]: @[{renamed.Value}]" + suffix);
        model.EntryEditor.IsDirty.Should().Be(initialState == DraftState.Unsaved);
        model.SearchText = renamed.Value;
        model.SearchResults.Should().ContainSingle().Which.Id.Should().Be(entry.Id);
        model.EntryEditor.Prose += fixture.Create<Paragraph>().Text;
        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        fixture.Store.SavedEntries.Last().Paragraphs.Select(paragraph => paragraph.Text).Should().OnlyContain(text => !text.Contains($"@[{character.Name.Value}]", StringComparison.Ordinal));
    }
}
