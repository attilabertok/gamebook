using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.BookSelection;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Tests.Component.Navigation;

public sealed class ReaderCommandTests
{
    [Fact]
    public async Task Command_availability_tracks_startup_and_shutdown()
    {
        var data = new GamebookFixture();
        var opening = data.Create<Entry>();
        using var fixture = new ReaderFixture(opening);
        var model = fixture.Freeze<MainWindowViewModel>();
        using var actions = fixture.Freeze<ReaderActions>();
        using var commands = fixture.Create<ReaderCommands>();
        commands.Restart.CanExecute(null).Should().BeFalse();
        commands.OpenBook.CanExecute(null).Should().BeTrue();
        await actions.StartAsync(opening.Id);
        commands.Restart.CanExecute(null).Should().BeTrue();
        await fixture.Lifetime.ShutdownAsync();
        commands.Restart.CanExecute(null).Should().BeFalse();
        commands.OpenBook.CanExecute(null).Should().BeFalse();
        model.HasStarted.Should().BeTrue();
    }

    [Fact]
    public async Task Cancelling_restart_preserves_the_frame_and_does_not_reload()
    {
        var data = new GamebookFixture();
        var opening = data.Create<Entry>();
        using var fixture = new ReaderFixture(opening);
        var model = fixture.Freeze<MainWindowViewModel>();
        await model.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        using var actions = fixture.Create<ReaderActions>();
        var before = model.CurrentReadingFrame;
        (await actions.RestartAsync()).Should().Be(UiOperationOutcome.Cancelled);
        model.CurrentReadingFrame.Equals(before).Should().BeTrue();
        fixture.Source.LoadedIds.Should().Equal(opening.Id);
    }

    [Fact]
    public async Task Failed_choice_reports_its_outcome_and_preserves_the_reading_frame()
    {
        var data = new GamebookFixture();
        var missing = data.Create<Entry>();
        var opening = data.Create<Entry>() with { Choices = [new Choice(data.Data.Lorem.Sentence(), missing.Id)] };
        using var fixture = new ReaderFixture(opening);
        var model = fixture.Freeze<MainWindowViewModel>();
        await model.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        using var actions = fixture.Create<ReaderActions>();
        var events = new List<ReaderNavigationFinished>();
        actions.NavigationFinished += events.Add;
        (await actions.FollowChoiceAsync(opening.Choices.Single())).Should().Be(UiOperationOutcome.Failed);
        var finished = events.Should().ContainSingle().Which;
        finished.Before.Equals(finished.After).Should().BeTrue();
        fixture.Errors.Should().ContainSingle();
    }

    [Fact]
    public async Task Restart_confirmation_blocks_duplicate_commands_until_the_decision_completes()
    {
        var data = new GamebookFixture();
        var opening = data.Create<Entry>();
        using var fixture = new ReaderFixture(opening);
        var decision = new TaskCompletionSource<ConfirmationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Inject<Func<CancellationToken, Task<ConfirmationResult>>>(_ => decision.Task);
        var model = fixture.Freeze<MainWindowViewModel>();
        await model.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        using var actions = fixture.Create<ReaderActions>();
        var restart = actions.RestartAsync();
        actions.CanExecute(ReaderActionKind.OpenBook).Should().BeFalse();
        (await actions.OpenBookAsync()).Should().Be(UiOperationOutcome.Cancelled);
        decision.SetResult(ConfirmationResult.Cancelled);
        await restart;
        actions.CanExecute(ReaderActionKind.OpenBook).Should().BeTrue();
    }

    [Fact]
    public async Task Replacing_a_book_can_retire_its_old_lifetime_without_waiting_on_itself()
    {
        using var fixture = new ReaderFixture();
        var path = fixture.Data.System.FilePath();
        fixture.Inject<Func<string?, CancellationToken, Task<Option<string>>>>((_, _) => Task.FromResult(Option<string>.Some(path)));
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => fixture.Lifetime.ShutdownAsync());
        var books = fixture.Create<ReaderBookActions>();
        var result = await books.OpenAsync(cancellationToken: TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);
        result.Should().Be(UiOperationOutcome.Completed);
        fixture.Lifetime.IsShutdownRequested.Should().BeTrue();
    }
}
