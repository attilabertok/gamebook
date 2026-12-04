using System.ComponentModel;
using Microsoft.Extensions.Logging;

namespace Gamebook.UI.Operations;

public sealed partial class BusyStateCapability(
    string parentViewModelName,
    Action? onBusyChanged = null,
    ILogger<BusyStateCapability>? logger = null) : INotifyPropertyChanged
{
    private int busyCount;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsBusy => busyCount > 0;

    public async Task RunAsync(Func<Task> action)
    {
        using var busyScope = Enter();
        await action();
    }

    public async Task<T> RunAsync<T>(Func<Task<T>> action)
    {
        using var busyScope = Enter();
        return await action();
    }

    private IDisposable Enter()
    {
        busyCount++;
        LogBusyEntered(parentViewModelName, busyCount);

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
        LogBusyExited(parentViewModelName, busyCount);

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
