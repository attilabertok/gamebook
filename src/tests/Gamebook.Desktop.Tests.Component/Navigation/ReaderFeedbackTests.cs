using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Reading;
using Gamebook.Testing.Common;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Tests.Component.Navigation;

public sealed class ReaderFeedbackTests
{
    [Theory]
    [InlineData(ReaderRecoveryKind.PathRetained)]
    [InlineData(ReaderRecoveryKind.NoStartedPath)]
    [InlineData(ReaderRecoveryKind.StateChanged)]
    public void Failure_copy_only_claims_retention_when_a_started_frame_is_unchanged(ReaderRecoveryKind expected)
    {
        var fixture = new GamebookFixture();
        var before = expected == ReaderRecoveryKind.NoStartedPath ? ReadingFrame.Empty : new ReadingFrame([fixture.Create<Entry>()]);
        var after = expected == ReaderRecoveryKind.StateChanged ? new ReadingFrame([fixture.Create<Entry>()]) : before;
        var feedback = ReaderFeedback.Complete(new ReaderNavigationFinished(ReaderActionKind.FollowChoice, UiOperationOutcome.Failed, before, after));
        feedback.HasFailure.Should().BeTrue();
        feedback.IsWorking.Should().BeFalse();
        feedback.Failure.Match(notice => notice.Recovery, () => throw new InvalidOperationException()).Should().Be(expected);
        feedback.FailureMessage.Contains("unchanged", StringComparison.Ordinal).Should().Be(expected == ReaderRecoveryKind.PathRetained);
    }

    [Theory]
    [InlineData(UiOperationOutcome.Completed)]
    [InlineData(UiOperationOutcome.Cancelled)]
    public void Successful_or_cancelled_actions_leave_no_failure_notice(UiOperationOutcome outcome)
    {
        var feedback = ReaderFeedback.Complete(new ReaderNavigationFinished(ReaderActionKind.Restart, outcome, ReadingFrame.Empty, ReadingFrame.Empty));
        feedback.HasFailure.Should().BeFalse();
        feedback.IsWorking.Should().BeFalse();
    }

    [Fact]
    public async Task Loading_feedback_and_choice_availability_follow_the_actual_action()
    {
        var data = new GamebookFixture();
        var branch = data.Create<Entry>();
        var opening = data.Create<Entry>() with { Choices = [new Choice(data.Data.Lorem.Sentence(), branch.Id)] };
        using var fixture = new ReaderFixture(opening, branch);
        fixture.Source.WithDelayedEntry(branch.Id);
        var model = fixture.Freeze<MainWindowViewModel>();
        await model.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        using var actions = fixture.Create<ReaderActions>();
        var operation = actions.FollowChoiceAsync(opening.Choices.Single());
        await fixture.Source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);
        actions.Feedback.IsWorking.Should().BeTrue();
        actions.Feedback.WorkingMessage.Should().NotBeNullOrWhiteSpace();
        actions.CanChoose.Should().BeFalse();
        actions.CanExecute(ReaderActionKind.OpenBook).Should().BeFalse();
        fixture.Source.ReleaseDelayedEntry(branch.Id);
        (await operation).Should().Be(UiOperationOutcome.Completed);
        actions.Feedback.IsWorking.Should().BeFalse();
        actions.Feedback.HasFailure.Should().BeFalse();
    }

    [Fact]
    public async Task Failed_book_replacement_reports_retention_and_a_new_action_clears_stale_feedback()
    {
        var data = new GamebookFixture();
        var opening = data.Create<Entry>();
        using var fixture = new ReaderFixture(opening);
        var failureDetails = data.Create<string>();
        fixture.Inject<Func<string?, CancellationToken, Task<Option<string>>>>((_, _) => Task.FromResult(Option<string>.Some(data.Data.System.FilePath())));
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => throw new InvalidOperationException(failureDetails));
        var model = fixture.Freeze<MainWindowViewModel>();
        await model.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        using var actions = fixture.Create<ReaderActions>();
        (await actions.OpenBookAsync()).Should().Be(UiOperationOutcome.Failed);
        actions.Feedback.FailureMessage.Should().Contain("unchanged").And.NotContain(failureDetails);
        (await actions.RestartAsync()).Should().Be(UiOperationOutcome.Cancelled);
        actions.Feedback.HasFailure.Should().BeFalse();
    }

    [Fact]
    public async Task Shutdown_cancels_loading_without_late_failure_feedback()
    {
        var data = new GamebookFixture();
        var branch = data.Create<Entry>();
        var opening = data.Create<Entry>() with { Choices = [new Choice(data.Data.Lorem.Sentence(), branch.Id)] };
        using var fixture = new ReaderFixture(opening, branch);
        fixture.Source.WithDelayedEntry(branch.Id);
        var model = fixture.Freeze<MainWindowViewModel>();
        await model.InitializeAsync(opening.Id, TestContext.Current.CancellationToken);
        using var actions = fixture.Create<ReaderActions>();
        var operation = actions.FollowChoiceAsync(opening.Choices.Single());
        await fixture.Source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);
        await fixture.Lifetime.ShutdownAsync();
        (await operation).Should().Be(UiOperationOutcome.Cancelled);
        actions.Feedback.IsWorking.Should().BeFalse();
        actions.Feedback.HasFailure.Should().BeFalse();
        fixture.Errors.Should().BeEmpty();
    }
}
