namespace Gamebook.Desktop.Tests.Component.Reading;

internal sealed class FakeDisposableProvider(List<string> events) : IDisposable, IAsyncDisposable
{
    public bool IsDisposed { get; private set; }

    public int DisposeCalls { get; private set; }

    public int DisposeAsyncCalls { get; private set; }

    public void Dispose()
    {
        DisposeCalls++;
        IsDisposed = true;
        events.Add("dispose");
    }

    public ValueTask DisposeAsync()
    {
        DisposeAsyncCalls++;
        IsDisposed = true;
        events.Add("dispose-async");
        return ValueTask.CompletedTask;
    }
}
