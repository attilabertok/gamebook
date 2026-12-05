using System.Collections.Immutable;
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
        (await model.RefreshReferencesAsync(TestContext.Current.CancellationToken)).Should().BeTrue();
        model.IsBusy.Should().BeFalse();
        notifications.Should().BeEquivalentTo(
            [
                .. ReferenceNotificationGroup(new(string.Empty, "0 scenes · 0 entries", false, true, "Loading references…", string.Empty)),
                .. ReferenceNotificationGroup(new(string.Empty, "0 scenes · 0 entries", false, true, "References not loaded", string.Empty)),
                .. ReferenceNotificationGroup(new(string.Empty, "0 scenes · 0 entries", false, true, "Loading references…", string.Empty)),
                .. ReferenceNotificationGroup(new(string.Empty, "0 scenes · 0 entries", true, false, "Saved content", string.Empty)),
            ],
            options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Invalidated_reference_load_does_not_replace_the_published_index_and_can_be_retried()
    {
        var fixture = new EditorFixture();
        var character = fixture.Create<Character>();
        var oldEntry = Entry("1", $"[{character.Name.Value}]: old reference");
        var newEntry = Entry("2", $"[{character.Name.Value}]: new reference");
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
        var oldReferences = ReferenceScenes(oldEntry, "old reference");
        var newReferences = ReferenceScenes(newEntry, "new reference");
        notifications.Should().BeEquivalentTo(
            [
                .. ReferenceNotificationGroup(new(oldReferences, "1 scene · 1 entry", false, false, "Loading references…", string.Empty)),
                ExpectedNotification(nameof(CharactersViewModel.IsReferenceIndexStale), new(oldReferences, "1 scene · 1 entry", false, true, "Loading references…", string.Empty)),
                ExpectedNotification(nameof(CharactersViewModel.ReferenceStatus), new(oldReferences, "1 scene · 1 entry", false, true, "Loading references…", string.Empty)),
                .. ReferenceNotificationGroup(new(oldReferences, "1 scene · 1 entry", false, true, "References not loaded", string.Empty)),
                .. ReferenceNotificationGroup(new(oldReferences, "1 scene · 1 entry", false, true, "Loading references…", string.Empty)),
                .. ReferenceNotificationGroup(new(newReferences, "1 scene · 1 entry", false, false, "Saved content", string.Empty)),
            ],
            options => options.WithStrictOrdering());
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
            notification.ReferenceStatus == "Could not load references. Use Refresh to retry.");
        var errorNotification = notifications.FindIndex(notification =>
            notification.Property == nameof(CharactersViewModel.ErrorMessage) &&
            notification.ErrorMessage == "reference load failed");
        errorNotification.Should().BeGreaterThanOrEqualTo(0).And.BeLessThan(failureNotification);
        notifications[failureNotification].ErrorMessage.Should().Be("reference load failed");
        notifications.Should().BeEquivalentTo(
            [
                ExpectedNotification(nameof(CharactersViewModel.ErrorMessage), new(string.Empty, "0 scenes · 0 entries", true, false, "Saved content", string.Empty)),
                .. ReferenceNotificationGroup(new(string.Empty, "0 scenes · 0 entries", false, false, "Loading references…", string.Empty)),
                ExpectedNotification(nameof(CharactersViewModel.ErrorMessage), new(string.Empty, "0 scenes · 0 entries", false, false, "Loading references…", "reference load failed")),
                .. ReferenceNotificationGroup(new(string.Empty, "0 scenes · 0 entries", false, false, "Could not load references. Use Refresh to retry.", "reference load failed")),
            ],
            options => options.WithStrictOrdering());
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

    private static List<ReferenceNotification> TrackReferenceNotifications(CharactersViewModel model)
    {
        var notifications = new List<ReferenceNotification>();
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(CharactersViewModel.ReferenceScenes) or
                nameof(CharactersViewModel.ReferenceSummary) or
                nameof(CharactersViewModel.HasNoReferences) or
                nameof(CharactersViewModel.IsReferenceIndexStale) or
                nameof(CharactersViewModel.ReferenceStatus) or
                nameof(CharactersViewModel.ErrorMessage))
            {
                notifications.Add(CaptureNotification(args.PropertyName, model));
            }
        };
        return notifications;
    }

    private static ImmutableArray<ReferenceNotification> ReferenceNotificationGroup(ReferenceSnapshot snapshot) =>
    [
        ExpectedNotification(nameof(CharactersViewModel.ReferenceScenes), snapshot),
        ExpectedNotification(nameof(CharactersViewModel.ReferenceSummary), snapshot),
        ExpectedNotification(nameof(CharactersViewModel.HasNoReferences), snapshot),
        ExpectedNotification(nameof(CharactersViewModel.IsReferenceIndexStale), snapshot),
        ExpectedNotification(nameof(CharactersViewModel.ReferenceStatus), snapshot),
    ];

    private static ReferenceNotification CaptureNotification(string? property, CharactersViewModel model) =>
        ExpectedNotification(property, new(
            ReferenceScenes(model),
            model.ReferenceSummary,
            model.HasNoReferences,
            model.IsReferenceIndexStale,
            model.ReferenceStatus,
            model.ErrorMessage));

    private static ReferenceNotification ExpectedNotification(string? property, ReferenceSnapshot snapshot) =>
        new(property, snapshot.Scenes, snapshot.Summary, snapshot.HasNoReferences, snapshot.IsStale, snapshot.Status, snapshot.ErrorMessage);

    private static string ReferenceScenes(CharactersViewModel model) =>
        string.Join(
            "; ",
            model.ReferenceScenes.SelectMany(scene => scene.Entries.Select(entry =>
                $"{scene.Path} | {entry.EntryId.Format()} | {entry.Kinds} | {entry.Excerpt}")));

    private static string ReferenceScenes(Entry entry, string excerpt) =>
        $"{entry.Id.Act.Value} / {entry.Id.Chapter.Value} / {entry.Id.Scene.Value} | {entry.Id.Format()} | Speaking | {excerpt}";

    private static Entry Entry(string code, string prose) =>
        new(
            new EntryId(new ActId("Act A"), new ChapterId("Chapter 1"), new SceneId("Scene East"), new EntryCode(code)),
            [new Paragraph(prose)],
            ImmutableArray<Choice>.Empty);

    private sealed record ReferenceSnapshot(string Scenes, string Summary, bool HasNoReferences, bool IsStale, string Status, string ErrorMessage);

    private sealed record ReferenceNotification(
        string? Property,
        string Scenes,
        string Summary,
        bool HasNoReferences,
        bool IsStale,
        string ReferenceStatus,
        string ErrorMessage);
}
