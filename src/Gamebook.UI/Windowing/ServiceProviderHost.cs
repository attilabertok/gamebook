namespace Gamebook.UI.Windowing;

public sealed class ServiceProviderHost : IAsyncDisposable
{
    private readonly IDisposable? serviceProvider;
    private readonly IAsyncDisposable? asyncServiceProvider;
    private readonly IWindowOperationLifetime windowLifetime;
    private readonly Lock disposeGate = new();
    private Task? disposeTask;

    public ServiceProviderHost(object serviceProvider, IWindowOperationLifetime windowLifetime)
    {
        this.serviceProvider = serviceProvider as IDisposable;
        asyncServiceProvider = serviceProvider as IAsyncDisposable;

        if (this.serviceProvider is null && asyncServiceProvider is null)
        {
            throw new ArgumentException(
                "The service provider must implement IDisposable or IAsyncDisposable.",
                nameof(serviceProvider));
        }

        this.windowLifetime = windowLifetime ?? throw new ArgumentNullException(nameof(windowLifetime));
    }

    public ValueTask DisposeAsync()
    {
        lock (disposeGate)
        {
            disposeTask ??= DisposeCoreAsync();
            return new ValueTask(disposeTask);
        }
    }

    private async Task DisposeCoreAsync()
    {
        await windowLifetime.ShutdownAsync();
        if (asyncServiceProvider is not null)
        {
            await asyncServiceProvider.DisposeAsync();
        }
        else
        {
            serviceProvider!.Dispose();
        }
    }
}
