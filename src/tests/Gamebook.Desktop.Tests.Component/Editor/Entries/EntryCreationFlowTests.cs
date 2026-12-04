using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation.EntryBrowser;
using Gamebook.Editor.Workspace;

namespace Gamebook.Desktop.Tests.Component.Editor.Entries;

public sealed class EntryCreationFlowTests
{
    [Theory]
    [InlineData("", "")]
    [InlineData("  \t\r\n ", "")]
    [InlineData("  Árvíz\t\r\n tükör  ", "Árvíz tükör")]
    public void Search_excerpt_normalizes_whitespace(string prose, string expected)
    {
        var entry = EditorTestSupport.CreateEntry("2A", prose);

        EntrySearchItem.From(entry).Excerpt.Should().Be(expected);
    }

    [Theory]
    [InlineData(119)]
    [InlineData(120)]
    [InlineData(121)]
    public void Search_excerpt_includes_the_ellipsis_within_120_characters(int length)
    {
        var prose = new string('a', length);
        var entry = EditorTestSupport.CreateEntry("2A", prose);

        EntrySearchItem.From(entry).Excerpt.Should().Be(length == 121 ? new string('a', 119) + "…" : prose);
    }

    [Fact]
    public void Search_excerpt_keeps_the_existing_UTF16_cut_inside_a_surrogate_pair()
    {
        var prefix = new string('é', 118);
        var entry = EditorTestSupport.CreateEntry("2A", prefix + "\uD83C\uDF19z");

        EntrySearchItem.From(entry).Excerpt.Should().Be(prefix + "\uD83C…");
    }

    [Fact]
    public void Renaming_a_character_refreshes_the_excerpt_and_keeps_the_full_search_text()
    {
        var fixture = new EditorFixture();
        var rename = new CharacterReferenceRename(fixture.Create<CharacterName>(), fixture.Create<CharacterName>());
        var tail = new string('x', 120) + " ending";
        var entry = EditorTestSupport.CreateEntry("2A", $"@[{rename.From.Value}]  {tail}");

        var renamed = EntrySearchItem.From(entry).RenameCharacter(rename);

        var mention = $"@[{rename.To.Value}]";
        renamed.Excerpt.Should().Be(mention + " " + new string('x', 118 - mention.Length) + "…");
        renamed.SearchContent.Should().Be($"{mention}  {tail}");
        renamed.Matches("ending").Should().BeTrue();
        renamed.Id.Should().Be(entry.Id);
    }

    [Fact]
    public async Task Saving_the_open_entry_preserves_an_explicit_next_entry_destination()
    {
        var fixture = new EditorFixture();
        var entry = fixture.Create<Entry>();
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
        var branch = EntryCreationContext.ForAct(fixture.Create<ActId>());
        model.SelectCreationContext(branch);
        model.EntryEditor.Prose = fixture.Create<Paragraph>().Text;

        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeTrue();

        model.SelectedCreationContext.Should().Be(branch);
    }

    [Fact]
    public void Next_entry_destination_follows_typed_location_unless_a_tree_location_is_selected()
    {
        var fixture = new EditorFixture();
        var id = fixture.Create<EntryId>();
        var model = fixture.Create<MainWindowViewModel>();
        model.EntryEditor.Act = id.Act.Value;
        model.EntryEditor.Chapter = id.Chapter.Value;
        model.EntryEditor.Scene = id.Scene.Value;

        model.SelectedCreationContext.Should().Be(EntryCreationContext.From(id));

        var branch = EntryCreationContext.ForAct(fixture.Create<ActId>());
        model.SelectCreationContext(branch);
        model.EntryEditor.Scene = fixture.Create<SceneId>().Value;
        model.SelectedCreationContext.Should().Be(branch);
    }

    [Fact]
    public void Preparing_a_chapter_then_typing_its_location_updates_the_next_entry_destination()
    {
        var fixture = new EditorFixture();
        var id = fixture.Create<EntryId>();
        var model = fixture.Create<MainWindowViewModel>();
        model.NewEntry(EntryCreationContext.ForAct(id.Act));
        model.EntryEditor.Chapter = id.Chapter.Value;
        model.EntryEditor.Scene = id.Scene.Value;

        model.SelectedCreationContext.Should().Be(EntryCreationContext.From(id));
        model.CreationDestination.Should().Contain(id.Chapter.Value).And.Contain(id.Scene.Value);
    }

    [Fact]
    public void Draft_location_ignores_descendants_with_a_missing_ancestor()
    {
        var fixture = new EditorFixture();
        var id = fixture.Create<EntryId>();

        EntryCreationContext.FromDraft(string.Empty, id.Chapter.Value, id.Scene.Value).Should().Be(EntryCreationContext.Empty);
        EntryCreationContext.FromDraft(id.Act.Value, string.Empty, id.Scene.Value).Should().Be(EntryCreationContext.ForAct(id.Act));
        EntryCreationContext.FromDraft(id.Act.Value, id.Chapter.Value, string.Empty).Should().Be(EntryCreationContext.ForChapter(id.Act, id.Chapter));
    }

    [Fact]
    public async Task New_entries_reuse_the_selected_location_without_copying_content()
    {
        var fixture = new EditorFixture();
        var entry = fixture.Create<Entry>();
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);

        model.NewEntry();

        model.EntryEditor.Act.Should().Be(entry.Id.Act.Value);
        model.EntryEditor.Chapter.Should().Be(entry.Id.Chapter.Value);
        model.EntryEditor.Scene.Should().Be(entry.Id.Scene.Value);
        model.EntryEditor.Code.Should().BeEmpty();
        model.EntryEditor.Prose.Should().BeEmpty();
        model.EntryEditor.Choices.Should().BeEmpty();
        model.EntryEditor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public void New_chapter_and_scene_keep_only_the_correct_ancestors()
    {
        var fixture = new EditorFixture();
        var id = fixture.Create<EntryId>();
        var context = EntryCreationContext.From(id);

        context.NewChapter().Act.Match(value => value, () => throw new InvalidOperationException()).Should().Be(id.Act);
        context.NewChapter().Chapter.Match(_ => false, () => true).Should().BeTrue();
        context.NewScene().Chapter.Match(value => value, () => throw new InvalidOperationException()).Should().Be(id.Chapter);
        context.NewScene().Scene.Match(_ => false, () => true).Should().BeTrue();
        context.Scene.Match(value => value, () => throw new InvalidOperationException()).Should().Be(id.Scene);
    }

    [Fact]
    public void Search_matches_prose_beyond_the_excerpt_and_keeps_the_full_identity()
    {
        var fixture = new EditorFixture();
        var suffix = fixture.Data.Lorem.Sentence();
        var prefix = fixture.Data.Random.String2(EntrySearchItem.MaximumExcerptLength + 1);
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph(prefix + suffix)] };

        var item = EntrySearchItem.From(entry);

        item.Excerpt.Length.Should().BeLessThanOrEqualTo(EntrySearchItem.MaximumExcerptLength);
        item.Matches(suffix.ToUpperInvariant()).Should().BeTrue();
        item.Matches(entry.Id.Chapter.Value).Should().BeTrue();
        item.Id.Should().Be(entry.Id);
    }
}
