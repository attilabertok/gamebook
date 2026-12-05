using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.Workspace;
using Gamebook.Testing.Common;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Acceptance.Editor.Playtesting;

public sealed class EditorPlaytestTests
{
    [Fact]
    public async Task Playtest_navigation_uses_reader_history_without_changing_saved_entries()
    {
        var fixture = new EditorFixture();
        var second = fixture.Create<Entry>();
        var first = fixture.Create<Entry>() with { Choices = [new Choice(fixture.Data.Lorem.Sentence(), second.Id)] };
        fixture.Inject<IEnumerable<Entry>>([first, second]);
        fixture.Inject(CharacterPalette.Empty);
        var model = fixture.Create<PlaytestViewModel>();
        var ct = TestContext.Current.CancellationToken;

        await model.StartAsync(first.Id, ct);
        await model.FollowAsync(second.Id, ct);
        model.CurrentEntryId.Should().Be(second.Id);
        await model.GoBackAsync(ct);
        model.CurrentEntryId.Should().Be(first.Id);
        await model.GoForwardAsync(ct);
        model.CurrentEntryId.Should().Be(second.Id);
        await model.RestartAsync(ct);
        model.CurrentEntryId.Should().Be(first.Id);
        first.Choices.Should().ContainSingle().Which.Target.Should().Be(second.Id);
    }

    [Fact]
    public async Task Missing_targets_preserve_the_current_frame_and_explain_the_problem()
    {
        var fixture = new EditorFixture();
        var missing = fixture.Create<EntryId>();
        var first = fixture.Create<Entry>() with { Choices = [new Choice(fixture.Data.Lorem.Sentence(), missing)] };
        fixture.Inject<IEnumerable<Entry>>([first]);
        fixture.Inject(CharacterPalette.Empty);
        var model = fixture.Create<PlaytestViewModel>();
        await model.StartAsync(first.Id, TestContext.Current.CancellationToken);

        (await model.FollowAsync(missing, TestContext.Current.CancellationToken)).Should().BeFalse();

        model.CurrentEntryId.Should().Be(first.Id);
        model.ErrorMessage.Should().Contain(missing.Code.Value);
    }

    [Fact]
    public async Task Saved_playtest_uses_an_explicit_alias_syntax_and_keeps_legacy_as_the_default()
    {
        var fixture = new EditorFixture();
        var character = fixture.Create<Character>();
        var prose = $"@[{character.Name.Value}](the captain)";
        var choiceText = $"Meet @[{character.Name.Value}](the captain)";
        var entry = fixture.Create<Entry>() with
        {
            Paragraphs = [new Paragraph(prose)],
            Choices = [new Choice(choiceText, fixture.Create<EntryId>())],
        };
        var model = new PlaytestViewModel([entry], new CharacterPalette([character]), MentionSyntax.Aliases);
        var legacy = new PlaytestViewModel([entry]);

        await model.StartAsync(entry.Id, TestContext.Current.CancellationToken);

        model.Syntax.Should().Be(MentionSyntax.Aliases);
        model.Story.SelectMany(paragraph => paragraph).Should().ContainSingle(line => line.Text == prose);
        model.Choices.Single().Text.Should().Be(choiceText);
        legacy.Syntax.Should().Be(MentionSyntax.Legacy);
    }

    [Fact]
    public async Task Draft_preview_entry_point_uses_the_authoring_session_syntax()
    {
        var fixture = new GamebookFixture();
        var character = fixture.Create<Character>();
        var store = new FakeGamebookStore();
        store.Characters.Add(character);
        var editorFixture = new EditorFixture(store, mentionSyntax: MentionSyntax.Aliases);
        var editor = editorFixture.Create<EntryEditorViewModel>();
        editor.Prose = $"@[{character.Name.Value}](the captain)";

        var preview = await editor.CreatePreviewAsync(TestContext.Current.CancellationToken);

        preview.Syntax.Should().Be(MentionSyntax.Aliases);
    }

    [Fact]
    public async Task Draft_preview_preserves_saved_paragraph_boundaries_until_prose_changes()
    {
        var fixture = new GamebookFixture();
        var savedParagraph = "@[Mira](a\n\n@[Ivo])";
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph(savedParagraph)] };
        var store = new FakeGamebookStore(entry);
        var editor = new EditorFixture(store, mentionSyntax: MentionSyntax.Aliases).Create<EntryEditorViewModel>();
        await editor.LoadAsync(entry.Id, TestContext.Current.CancellationToken);

        var unchangedPreview = await editor.CreatePreviewAsync(TestContext.Current.CancellationToken);

        unchangedPreview.Paragraphs.Should().Equal(savedParagraph);
        editor.Prose = "First edited paragraph\n\nSecond edited paragraph";
        var editedPreview = await editor.CreatePreviewAsync(TestContext.Current.CancellationToken);
        editedPreview.Paragraphs.Should().Equal("First edited paragraph", "Second edited paragraph");

        (await editor.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        var saved = (await store.LoadEntry(entry.Id, TestContext.Current.CancellationToken)).Match(
            static value => value,
            static _ => throw new InvalidOperationException("The edited entry could not be reloaded."));
        saved.Paragraphs.Should().Equal(
            new Paragraph("First edited paragraph"),
            new Paragraph("Second edited paragraph"));
    }

    [Fact]
    public async Task Saved_playtest_entry_point_uses_the_authoring_session_syntax()
    {
        var fixture = new GamebookFixture();
        var character = fixture.Create<Character>();
        var entry = fixture.Create<Entry>();
        var store = new FakeGamebookStore(entry);
        store.Characters.Add(character);
        var editorFixture = new EditorFixture(store, mentionSyntax: MentionSyntax.Aliases);
        var mainWindow = editorFixture.Create<MainWindowViewModel>();

        var playtestResult = await mainWindow.CreatePlaytestAsync(TestContext.Current.CancellationToken);
        var playtest = playtestResult.Match(
            static value => value,
            static _ => throw new InvalidOperationException("The saved playtest could not be created."));

        playtest.Syntax.Should().Be(MentionSyntax.Aliases);
    }
}
