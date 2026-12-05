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

    [Theory]
    [InlineData(MentionSyntax.Legacy, 2, "@[Anna](open", "@[Anna](captain)) @@[Ann] @[Bob](friend)")]
    [InlineData(MentionSyntax.Aliases, 1, "@[Ann](open", "@[Anna](captain)) @@[Ann] @[Bob](friend)")]
    public async Task Rename_keeps_paragraph_boundaries_across_saved_and_open_draft_content(
        MentionSyntax syntax,
        int expectedCount,
        string expectedFirstParagraph,
        string expectedSecondParagraph)
    {
        string[] originalParagraphs = ["@[Ann](open", "@[Ann](captain)) @@[Ann] @[Bob](friend)"];
        string[] expectedParagraphs = [expectedFirstParagraph, expectedSecondParagraph];
        var dialogs = new RecordingDialogService { Answer = true };
        var fixture = new EditorFixture(dialogs: dialogs, mentionSyntax: syntax);
        var character = CharacterName.Create("Ann").Match(name => name, _ => throw new InvalidOperationException());
        var target = CharacterName.Create("Anna").Match(name => name, _ => throw new InvalidOperationException());
        var entry = fixture.Create<Entry>() with { Paragraphs = [.. originalParagraphs.Select(text => new Paragraph(text))] };
        fixture.Store.Characters.Add(new Character(character, NameColor.Default));
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.RefreshTreeAsync(TestContext.Current.CancellationToken);
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        await model.Characters.RefreshAsync(TestContext.Current.CancellationToken);
        model.EntryEditor.Prose += " draft edit";

        (await model.Characters.RenameAsync(model.Characters.Items.Single(), target.Value, TestContext.Current.CancellationToken)).Should().BeTrue();

        dialogs.RenameConfirmations.Should().Equal(expectedCount);
        var saved = await fixture.Store.LoadEntry(entry.Id, TestContext.Current.CancellationToken);
        saved.Match(
            onSuccess: loaded => loaded.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal(expectedParagraphs),
            onFailure: error => throw new InvalidOperationException(error.ToString()));
        model.EntryEditor.Prose.Should().Be(string.Join("\n\n", expectedParagraphs) + " draft edit");
        model.EntryEditor.IsDirty.Should().BeTrue();
        model.SearchText = "Anna";
        model.SearchResults.Should().ContainSingle()
            .Which.SearchContent.Should().Be(string.Join(Environment.NewLine, expectedParagraphs));
    }

    [Fact]
    public async Task Rename_preserves_whitespace_and_dirty_state_in_an_edited_draft()
    {
        const string savedText = "@[Ann]";
        const string editedText = "@[Ann]\n\n ";
        var dialogs = new RecordingDialogService { Answer = true };
        var fixture = new EditorFixture(dialogs: dialogs);
        var character = CharacterName.Create("Ann").Match(name => name, _ => throw new InvalidOperationException());
        var target = CharacterName.Create("Ada").Match(name => name, _ => throw new InvalidOperationException());
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph(savedText)] };
        fixture.Store.Characters.Add(new Character(character, NameColor.Default));
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.RefreshTreeAsync(TestContext.Current.CancellationToken);
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        await model.Characters.RefreshAsync(TestContext.Current.CancellationToken);
        model.EntryEditor.Prose = editedText;
        model.EntryEditor.IsDirty.Should().BeTrue();

        (await model.Characters.RenameAsync(model.Characters.Items.Single(), target.Value, TestContext.Current.CancellationToken)).Should().BeTrue();

        model.EntryEditor.Prose.Should().Be("@[Ada]\n\n ");
        model.EntryEditor.IsDirty.Should().BeTrue();
        dialogs.RenameConfirmations.Should().Equal(1);
    }

    [Fact]
    public async Task Rename_uses_the_saved_paragraph_boundary_when_prose_contains_blank_lines()
    {
        const string original = "@[Bob](open\n\n@[Ann](nested))";
        var dialogs = new RecordingDialogService { Answer = true };
        var fixture = new EditorFixture(dialogs: dialogs, mentionSyntax: MentionSyntax.Aliases);
        var character = CharacterName.Create("Ann").Match(name => name, _ => throw new InvalidOperationException());
        var target = CharacterName.Create("Ada").Match(name => name, _ => throw new InvalidOperationException());
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph(original)] };
        fixture.Store.Characters.Add(new Character(character, NameColor.Default));
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.RefreshTreeAsync(TestContext.Current.CancellationToken);
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        await model.Characters.RefreshAsync(TestContext.Current.CancellationToken);
        model.EntryEditor.Prose.Should().Be(original);
        model.EntryEditor.IsDirty.Should().BeFalse();

        (await model.Characters.RenameAsync(model.Characters.Items.Single(), target.Value, TestContext.Current.CancellationToken)).Should().BeTrue();

        dialogs.RenameConfirmations.Should().Equal(0);
        model.EntryEditor.Prose.Should().Be(original);
        model.EntryEditor.IsDirty.Should().BeFalse();
        var saved = await fixture.Store.LoadEntry(entry.Id, TestContext.Current.CancellationToken);
        saved.Match(
            onSuccess: loaded => loaded.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal(original),
            onFailure: error => throw new InvalidOperationException(error.ToString()));
    }

    [Fact]
    public async Task Rename_uses_editor_paragraph_boundaries_for_genuinely_edited_prose()
    {
        const string savedText = "@[Bob](open\n\n@[Ann](nested))";
        const string editedText = "@[Bob](open\n\n@[Ann](nested)) draft edit";
        const string expectedDraft = "@[Bob](open\n\n@[Ada](nested)) draft edit";
        var dialogs = new RecordingDialogService { Answer = true };
        var fixture = new EditorFixture(dialogs: dialogs, mentionSyntax: MentionSyntax.Aliases);
        var character = CharacterName.Create("Ann").Match(name => name, _ => throw new InvalidOperationException());
        var target = CharacterName.Create("Ada").Match(name => name, _ => throw new InvalidOperationException());
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph(savedText)] };
        fixture.Store.Characters.Add(new Character(character, NameColor.Default));
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.RefreshTreeAsync(TestContext.Current.CancellationToken);
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        await model.Characters.RefreshAsync(TestContext.Current.CancellationToken);
        model.EntryEditor.Prose = editedText;
        model.EntryEditor.IsDirty.Should().BeTrue();

        (await model.Characters.RenameAsync(model.Characters.Items.Single(), target.Value, TestContext.Current.CancellationToken)).Should().BeTrue();

        dialogs.RenameConfirmations.Should().Equal(0);
        model.EntryEditor.Prose.Should().Be(expectedDraft);
        model.EntryEditor.IsDirty.Should().BeTrue();
        var saved = await fixture.Store.LoadEntry(entry.Id, TestContext.Current.CancellationToken);
        saved.Match(
            onSuccess: loaded => loaded.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal(savedText),
            onFailure: error => throw new InvalidOperationException(error.ToString()));
    }

    [Fact]
    public async Task Rename_updates_a_speaker_after_a_carriage_return_and_saves_the_dirty_draft()
    {
        const string original = "Intro\r[Ann]: hi";
        const string edited = "Intro\r[Ann]: hi!";
        const string renamed = "Intro\r[Ada]: hi!";
        var dialogs = new RecordingDialogService { Answer = true };
        var fixture = new EditorFixture(dialogs: dialogs);
        var character = CharacterName.Create("Ann").Match(name => name, _ => throw new InvalidOperationException());
        var target = CharacterName.Create("Ada").Match(name => name, _ => throw new InvalidOperationException());
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph(original)] };
        fixture.Store.Characters.Add(new Character(character, NameColor.Default));
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.RefreshTreeAsync(TestContext.Current.CancellationToken);
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        await model.Characters.RefreshAsync(TestContext.Current.CancellationToken);
        model.EntryEditor.Prose = edited;
        model.EntryEditor.IsDirty.Should().BeTrue();

        (await model.Characters.RenameAsync(model.Characters.Items.Single(), target.Value, TestContext.Current.CancellationToken)).Should().BeTrue();

        dialogs.RenameConfirmations.Should().Equal(1);
        model.EntryEditor.Prose.Should().Be(renamed);
        model.EntryEditor.IsDirty.Should().BeTrue();
        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        var saved = await fixture.Store.LoadEntry(entry.Id, TestContext.Current.CancellationToken);
        saved.Match(
            onSuccess: loaded => loaded.Paragraphs.Select(paragraph => paragraph.Text).Should().Equal("Intro\n[Ada]: hi!"),
            onFailure: error => throw new InvalidOperationException(error.ToString()));
    }
}
