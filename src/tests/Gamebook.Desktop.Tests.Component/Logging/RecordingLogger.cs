using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Component.Logging;

internal sealed class RecordingLogger<T>(LogLevel minimumLevel = LogLevel.Trace) : ILogger<T>
{
    private readonly AsyncLocal<ImmutableStack<IReadOnlyDictionary<string, object?>>?> scopes = new();

    public ConcurrentQueue<RecordedLog> Events { get; } = new();

    public IDisposable BeginScope<TState>(TState state)
        where TState : notnull
    {
        var previous = scopes.Value ?? ImmutableStack<IReadOnlyDictionary<string, object?>>.Empty;
        scopes.Value = previous.Push(Properties(state));
        return new Scope(() => scopes.Value = previous);
    }

    public bool IsEnabled(LogLevel logLevel) => logLevel >= minimumLevel;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel))
        {
            var context = (scopes.Value ?? ImmutableStack<IReadOnlyDictionary<string, object?>>.Empty)
                .Reverse().SelectMany(scope => scope).GroupBy(pair => pair.Key).ToDictionary(group => group.Key, group => group.Last().Value);
            Events.Enqueue(new RecordedLog(logLevel, eventId, formatter(state, exception), Properties(state), context, exception));
        }
    }

    private static IReadOnlyDictionary<string, object?> Properties<TState>(TState state) =>
        state is IEnumerable<KeyValuePair<string, object?>> values ? values.ToDictionary(pair => pair.Key, pair => pair.Value) : ImmutableDictionary<string, object?>.Empty;

    private sealed class Scope(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }
}
