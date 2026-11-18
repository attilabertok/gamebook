using AutoFixture;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class CharacterRenameSynchronizationTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Rename_updates_the_open_draft_its_baseline_and_saved_search_without_losing_edits(bool editBeforeRename)
    {
        var fixture = new EditorFixture(dialogs: new CharactersViewModelTests.RecordingDialogService { Answer = true });
        var character = fixture.Create<Character>();
        var renamed = fixture.Create<CharacterName>();
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph($"[{character.Name.Value}]: @[{character.Name.Value}]")] };
        fixture.Store.Characters.Add(character);
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.RefreshTreeAsync(TestContext.Current.CancellationToken);
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        await model.Characters.RefreshAsync(TestContext.Current.CancellationToken);
        var suffix = editBeforeRename ? fixture.Create<Paragraph>().Text : string.Empty;
        model.EntryEditor.Prose += suffix;

        (await model.Characters.RenameAsync(model.Characters.Items.Single(), renamed.Value, TestContext.Current.CancellationToken)).Should().BeTrue();

        model.EntryEditor.Prose.Should().Be($"[{renamed.Value}]: @[{renamed.Value}]" + suffix);
        model.EntryEditor.IsDirty.Should().Be(editBeforeRename);
        model.SearchText = renamed.Value;
        model.SearchResults.Should().ContainSingle().Which.Id.Should().Be(entry.Id);
        model.EntryEditor.Prose += fixture.Create<Paragraph>().Text;
        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        fixture.Store.SavedEntries.Last().Paragraphs.Select(paragraph => paragraph.Text).Should().OnlyContain(text => !text.Contains($"@[{character.Name.Value}]", StringComparison.Ordinal));
    }
}
