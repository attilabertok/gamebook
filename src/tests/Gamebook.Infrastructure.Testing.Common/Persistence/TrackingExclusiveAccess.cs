using Gamebook.Infrastructure.Persistence;

namespace Gamebook.Infrastructure.Tests.Persistence;

internal sealed class TrackingExclusiveAccess : IDatabaseSelectionPreferenceStoreExclusiveAccess
{
    private readonly object gate = new();
    private int concurrentExecutions;

    public int MaximumConcurrentExecutions { get; private set; }

    public void Execute(Action action)
    {
        lock (gate)
        {
            concurrentExecutions++;
            MaximumConcurrentExecutions = Math.Max(MaximumConcurrentExecutions, concurrentExecutions);

            try
            {
                Thread.Sleep(5);
                action();
            }
            finally
            {
                concurrentExecutions--;
            }
        }
    }
}
