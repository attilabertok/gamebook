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
}
