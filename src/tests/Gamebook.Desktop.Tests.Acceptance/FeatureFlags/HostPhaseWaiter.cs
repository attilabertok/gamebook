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
            if (condition())
            {
                return;
            }

            if (exited is not null)
            {
                throw new InvalidOperationException($"Host exited with code {exited} before {description}");
            }

            if (overall.Elapsed >= overallBudget)
            {
                throw new TimeoutException($"Test budget of {overallBudget} was exhausted while waiting for {description}");
            }

            if (phase.Elapsed >= phaseTimeout)
            {
                throw new TimeoutException($"Timed out after {phaseTimeout} waiting for {description}");
            }

            await Task.Delay(25, cancellationToken);
        }
    }
}
