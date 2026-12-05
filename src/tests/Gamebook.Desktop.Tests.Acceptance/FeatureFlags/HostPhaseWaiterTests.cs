using FluentAssertions;

namespace Gamebook.Desktop.Tests.Acceptance.FeatureFlags;

public class HostPhaseWaiterTests
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan Long = TimeSpan.FromMinutes(10);

    [Fact]
    public async Task A_host_that_exits_early_fails_immediately_with_its_exit_code()
    {
        var waiter = new HostPhaseWaiter(() => 3, Long);

        var act = () => waiter.WaitAsync(() => false, "readiness", Long, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>()).WithMessage("*code 3*readiness*");
    }

    [Fact]
    public async Task A_state_reached_just_before_the_host_exits_is_not_reported_as_missing()
    {
        var exited = false;
        var waiter = new HostPhaseWaiter(
            () =>
            {
                exited = true;
                return 0;
            },
            Long);

        await waiter.WaitAsync(() => exited, "marker", Long, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task A_stalled_host_fails_at_the_phase_deadline()
    {
        var waiter = new HostPhaseWaiter(() => null, Long);

        var act = () => waiter.WaitAsync(() => false, "readiness", Short, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<TimeoutException>()).WithMessage("Timed out after*readiness");
    }

    [Fact]
    public async Task Consecutive_phases_cannot_exceed_the_overall_budget()
    {
        var waiter = new HostPhaseWaiter(() => null, Short);

        var act = () => waiter.WaitAsync(() => false, "readiness", Long, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<TimeoutException>()).WithMessage("Test budget*readiness");
    }

    [Fact]
    public async Task A_state_reached_after_the_phase_deadline_is_a_failure()
    {
        var waiter = new HostPhaseWaiter(() => null, Long);

        var act = () => waiter.WaitAsync(
            () =>
            {
                Thread.Sleep(Short * 2);
                return true;
            },
            "readiness",
            Short,
            TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<TimeoutException>()).WithMessage("Timed out after*readiness");
    }

    [Fact]
    public async Task A_state_reached_in_a_later_phase_after_the_budget_is_exhausted_is_a_failure()
    {
        var waiter = new HostPhaseWaiter(() => null, Short);
        await waiter.WaitAsync(() => true, "first phase", Long, TestContext.Current.CancellationToken);
        await Task.Delay(Short * 2, TestContext.Current.CancellationToken);

        var act = () => waiter.WaitAsync(() => true, "second phase", Long, TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<TimeoutException>()).WithMessage("Test budget*second phase");
    }

    [Fact]
    public async Task A_fixed_pause_is_cut_short_and_fails_when_it_would_exceed_the_budget()
    {
        var waiter = new HostPhaseWaiter(() => null, Short);
        using var guard = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        guard.CancelAfter(TimeSpan.FromSeconds(30));

        var act = () => waiter.PauseAsync(Long, guard.Token);

        await act.Should().ThrowAsync<TimeoutException>();
    }

    [Fact]
    public async Task A_pause_equal_to_a_fractional_millisecond_budget_always_fails()
    {
        var budget = TimeSpan.FromTicks(15_000);
        for (var attempt = 0; attempt < 50; attempt++)
        {
            var waiter = new HostPhaseWaiter(() => null, budget);

            var act = () => waiter.PauseAsync(budget, TestContext.Current.CancellationToken);

            await act.Should().ThrowAsync<TimeoutException>();
        }
    }
}
