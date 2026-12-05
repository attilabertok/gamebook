using System.Globalization;
using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Errors;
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
        var notifications = TrackReferenceNotifications(model);
        fixture.Store.DelayNextEntriesLoad();
        using var cancellation = new CancellationTokenSource();
        var operation = model.RefreshReferencesAsync(cancellation.Token);
        await fixture.Store.WaitForDelayedEntriesLoadToStartAsync(TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await ((Func<Task>)(async () => await operation)).Should().ThrowAsync<OperationCanceledException>();

        model.ReferenceStatus.Should().NotBe("Loading references…");
        model.IsBusy.Should().BeFalse();
        GetReferenceNotificationGroups(notifications).Should().Equal("Loading references…", "References not loaded");
        (await model.RefreshReferencesAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
    }

    [Fact]
    public async Task Invalidated_reference_load_does_not_replace_the_published_index_and_can_be_retried()
    {
        var fixture = new EditorFixture();
        var character = fixture.Create<Character>();
        var oldEntry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph($"[{character.Name.Value}]: old reference")] };
        var newEntry = fixture.Create<Entry>() with { Paragraphs = [new Paragraph($"[{character.Name.Value}]: new reference")] };
        fixture.Store.Characters.Add(character);
        fixture.Store.Replace(oldEntry);
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        model.Selected = model.Items.Single();
        var notifications = TrackReferenceNotifications(model);
        fixture.Store.Replace(newEntry);
        fixture.Store.DelayNextEntriesLoad();

        var refresh = model.RefreshReferencesAsync(TestContext.Current.CancellationToken);
        await fixture.Store.WaitForDelayedEntriesLoadToStartAsync(TestContext.Current.CancellationToken);
        model.InvalidateReferences();
        fixture.Store.ReleaseDelayedEntriesLoad();

        (await refresh).Should().BeFalse();
        model.ReferenceScenes.SelectMany(scene => scene.Entries).Select(entry => entry.EntryId).Should().Contain(oldEntry.Id).And.NotContain(newEntry.Id);
        model.IsReferenceIndexStale.Should().BeTrue();
        model.ReferenceStatus.Should().Be("References not loaded");
        model.IsBusy.Should().BeFalse();

        (await model.RefreshReferencesAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        model.ReferenceScenes.SelectMany(scene => scene.Entries).Select(entry => entry.EntryId).Should().ContainSingle().Which.Should().Be(newEntry.Id);
        model.IsReferenceIndexStale.Should().BeFalse();
        model.ReferenceStatus.Should().Be("Saved content");
        model.IsBusy.Should().BeFalse();
        GetReferenceNotificationGroups(notifications).Should().Equal(
            "Loading references…",
            "References not loaded",
            "Loading references…",
            "Saved content");
    }

    [Fact]
    public async Task Failed_reference_refresh_sets_the_error_before_notifying_the_failed_status()
    {
        var fixture = new EditorFixture();
        fixture.Store.Characters.Add(fixture.Create<Character>());
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        (await model.AddAsync(" ", TestContext.Current.CancellationToken)).Should().BeFalse();
        fixture.Store.LoadEntriesFailure = new EditorDatabaseFailure("reference load failed");
        var notifications = TrackReferenceNotifications(model);

        (await model.RefreshReferencesAsync(TestContext.Current.CancellationToken)).Should().BeFalse();

        var failureNotification = notifications.FindIndex(notification =>
            notification.Property == nameof(CharactersViewModel.ReferenceStatus) &&
            notification.Status == "Could not load references. Use Refresh to retry.");
        var errorNotification = notifications.FindIndex(notification =>
            notification.Property == nameof(CharactersViewModel.ErrorMessage) &&
            notification.Error == "reference load failed");
        errorNotification.Should().BeGreaterThanOrEqualTo(0).And.BeLessThan(failureNotification);
        notifications[failureNotification].Error.Should().Be("reference load failed");
        GetReferenceNotificationGroups(notifications).Should().Equal("Loading references…", "Could not load references. Use Refresh to retry.");
        model.IsBusy.Should().BeFalse();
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

    private static List<(string? Property, string Status, string Error)> TrackReferenceNotifications(CharactersViewModel model)
    {
        var notifications = new List<(string? Property, string Status, string Error)>();
        model.PropertyChanged += (_, args) => notifications.Add((args.PropertyName, model.ReferenceStatus, model.ErrorMessage));
        return notifications;
    }

    private static IEnumerable<string> GetReferenceNotificationGroups(List<(string? Property, string Status, string Error)> notifications)
    {
        string[] group =
        [
            nameof(CharactersViewModel.ReferenceScenes),
            nameof(CharactersViewModel.ReferenceSummary),
            nameof(CharactersViewModel.HasNoReferences),
            nameof(CharactersViewModel.IsReferenceIndexStale),
            nameof(CharactersViewModel.ReferenceStatus),
        ];

        return notifications
            .Select((notification, index) => (Notification: notification, Index: index))
            .Where(item => item.Index >= group.Length - 1 &&
                group.SequenceEqual(notifications.Skip(item.Index - group.Length + 1).Take(group.Length).Select(notification => notification.Property)))
            .Select(item => item.Notification.Status);
    }
}
