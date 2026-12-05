using System.Diagnostics;

namespace Gamebook.Desktop.Tests.Acceptance.FeatureFlags;

// Waits for a child process to reach a state under wall-clock deadlines: one per phase and one for the whole test.
// Progress is never inferred from process activity, so a stalled child and a spinning child both fail at the deadline.
internal sealed class HostPhaseWaiter(Func<int?> exitCode, TimeSpan overallBudget)
{
    private readonly Stopwatch overall = Stopwatch.StartNew();

    public async Task WaitAsync(Func<bool> condition, string description, TimeSpan phaseTimeout, CancellationToken cancellationToken)
    {
        var phase = Stopwatch.StartNew();
        while (true)
        {
            // Observe the exit before the condition so a state reached just before exiting is not reported as missing.
            var exited = exitCode();
            var reached = condition();

            // Deadlines are absolute: a state reached after them is a failure, not a late success.
            if (overall.Elapsed >= overallBudget)
            {
                throw new TimeoutException($"Test budget of {overallBudget} was exhausted while waiting for {description}");
            }

            if (phase.Elapsed >= phaseTimeout)
            {
                throw new TimeoutException($"Timed out after {phaseTimeout} waiting for {description}");
            }

            if (reached)
            {
                return;
            }

            if (exited is not null)
            {
                throw new InvalidOperationException($"Host exited with code {exited} before {description}");
            }

            await Task.Delay(25, cancellationToken);
        }
    }

    // Fixed pauses count against the same budget. A pause that reaches the budget always fails, even if the timer
    // wakes marginally early (Task.Delay truncates fractional milliseconds), so no clock comparison decides it.
    public async Task PauseAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        var remaining = overallBudget - overall.Elapsed;
        var exhaustsBudget = duration >= remaining;
        if (remaining > TimeSpan.Zero)
        {
            await Task.Delay(exhaustsBudget ? remaining : duration, cancellationToken);
        }

        if (exhaustsBudget)
        {
            throw new TimeoutException($"Test budget of {overallBudget} was exhausted by a pause of {duration}");
        }

        EnsureWithinBudget();
    }

    public void EnsureWithinBudget()
    {
        if (overall.Elapsed >= overallBudget)
        {
            throw new TimeoutException($"Test budget of {overallBudget} was exhausted");
        }
    }
}
