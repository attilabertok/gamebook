using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Playtesting;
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
}
