using System.ComponentModel;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI;

public sealed class BusyStateCapability(
    string parentViewModelName,
    Action? onBusyChanged = null,
    ILogger<BusyStateCapability>? logger = null) : INotifyPropertyChanged
{
    private readonly ILogger<BusyStateCapability> logger = logger ?? NullLogger<BusyStateCapability>.Instance;

    private int busyCount;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsBusy => busyCount > 0;

    public async Task RunAsync(Func<Task> action)
    {
        using var _ = Enter();
        await action();
    }

    public async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        using var _ = Enter();
        return await action();
    }

    private IDisposable Enter()
    {
        busyCount++;
        logger.LogDebug("{ParentViewModelName} entering busy state. Busy count: {BusyCount}", parentViewModelName, busyCount);

        if (busyCount == 1)
        {
            NotifyBusyChanged();
        }

        return new BusyScope(this);
    }

    private void NotifyBusyChanged()
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(nameof(IsBusy)));

        onBusyChanged?.Invoke();
    }

    private void Exit()
    {
        busyCount--;
        logger.LogDebug("{ParentViewModelName} exiting busy state. Busy count: {BusyCount}", parentViewModelName, busyCount);

        if (busyCount == 0)
        {
            NotifyBusyChanged();
        }
    }

    private sealed class BusyScope(BusyStateCapability state) : IDisposable
    {
        private bool disposed;

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            state.Exit();
        }
    }
}
