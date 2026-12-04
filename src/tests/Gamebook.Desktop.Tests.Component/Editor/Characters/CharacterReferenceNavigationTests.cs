using System.Globalization;
using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Characters;

namespace Gamebook.Desktop.Tests.Component.Editor.Characters;

public sealed class CharacterReferenceNavigationTests
{
    [Theory]
    [InlineData("0 scenes · 0 entries")]
    [InlineData("1 scene · 1 entry", 1)]
    [InlineData("1 scene · 2 entries", 2)]
    [InlineData("2 scenes · 1 entry", 1, 0)]
    public void Reference_summary_counts_scenes_and_entries_independently(string expected, params int[] entriesPerScene)
    {
        var fixture = new EditorFixture();
        var scenes = entriesPerScene.Select(count => new CharacterSceneReferences(
            fixture.Create<SceneId>().Value,
            [.. fixture.CreateMany<EntryId>(count).Select(id => new CharacterEntryReferences(id, "Speaking", "Hello."))]));
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("hu-HU");
            CharacterReferencesViewModel.Summarize([.. scenes]).Should().Be(expected);
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public async Task Cancelled_reference_refresh_stops_showing_loading_and_can_be_retried()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<CharactersViewModel>();
        fixture.Store.DelayNextEntriesLoad();
        using var cancellation = new CancellationTokenSource();
        var operation = model.RefreshReferencesAsync(cancellation.Token);
        await fixture.Store.WaitForDelayedEntriesLoadToStartAsync(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await ((Func<Task>)(async () => await operation)).Should().ThrowAsync<OperationCanceledException>();

        model.ReferenceStatus.Should().NotBe("Loading references…");
        (await model.RefreshReferencesAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task Reference_filters_distinguish_speaking_from_inline_mentions()
    {
        var fixture = new EditorFixture();
        var character = fixture.Create<Character>();
        var entry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph($"[{character.Name.Value}]: @[{character.Name.Value}]")] };
        fixture.Store.Characters.Add(character);
        fixture.Store.Replace(entry);
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        model.Selected = model.Items[0];

        model.SelectedReferenceFilter = CharacterReferenceFilter.Speaking;
        model.ReferenceSummary.Should().Be("1 scene · 1 entry");
        model.ReferenceScenes.Should().ContainSingle().Which.Entries.Should().ContainSingle().Which.Kinds.Should().Be("Speaking");
        model.SelectedReferenceFilter = CharacterReferenceFilter.Mentioned;
        model.ReferenceScenes.Should().ContainSingle().Which.Entries.Should().ContainSingle().Which.Kinds.Should().Be("Mentioned");
    }

    [Fact]
    public void Scene_grouping_does_not_merge_equal_names_under_different_acts()
    {
        var fixture = new EditorFixture();
        var id = fixture.Create<EntryId>();
        var otherAct = new ActId(id.Act.Value + fixture.Create<EntryCode>().Value);
        var name = fixture.Create<CharacterName>().Value;
        var excerpt = fixture.Create<Paragraph>().Text;
        var first = new CharacterReference(name, new CharacterReferenceLocation(id, 0, 0), CharacterReferenceKind.Speaker, excerpt);
        var second = first with { Location = first.Location with { EntryId = new EntryId(otherAct, id.Chapter, id.Scene, id.Code) } };

        var groups = CharacterReferencesViewModel.Group([first, second]);

        groups.Should().HaveCount(2);
        groups.Select(group => group.Path).Should().Equal(
            $"{id.Act.Value} / {id.Chapter.Value} / {id.Scene.Value}",
            $"{otherAct.Value} / {id.Chapter.Value} / {id.Scene.Value}");
        groups.All(group => group.Entries.Length == 1).Should().BeTrue();
    }
}
