using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using Gamebook.Desktop.Startup;
using Gamebook.Editor.Startup;
using Gamebook.Infrastructure.Logging;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.LifetimeHost;

// Runs the real reader or editor App on a real classic desktop lifetime (headless platform) so a parent test can
// observe process-level shutdown. Arguments: reader|editor <control directory>. The parent drives the process by
// creating the "release" and "close" marker files; the host reports progress through marker files and events.log.
internal static class Program
{
    private static readonly TimeSpan MarkerTimeout = TimeSpan.FromSeconds(60);

    public static int Main(string[] args)
    {
        var kind = args[0];
        var controlDirectory = args[1];
        var baseDirectory = Path.Combine(controlDirectory, "base");
        Directory.CreateDirectory(baseDirectory);
        var events = new EventLog(Path.Combine(controlDirectory, "events.log"));

        Action<IServiceProvider> initializeDatabase = serviceProvider =>
        {
            Mark(controlDirectory, "init-started");
            WaitForMarker(controlDirectory, "release");
            if (kind == "reader")
            {
                DesktopComposition.InitializeDatabase(serviceProvider);
            }
            else
            {
                EditorComposition.InitializeDatabase(serviceProvider);
            }

            Mark(controlDirectory, "init-finished");
        };

        Func<Avalonia.Application> createApp = kind == "reader"
            ? () => new Gamebook.Desktop.Startup.App(
                new DesktopComposition(ApplicationLogHost.Silent, null, initializeDatabase),
                events.For<Gamebook.Desktop.Startup.App>(),
                baseDirectory)
            : () => new Gamebook.Editor.Startup.App(
                new EditorComposition(ApplicationLogHost.Silent, null, initializeDatabase),
                events.For<Gamebook.Editor.Startup.App>(),
                baseDirectory);

        StartCloseWatcher(controlDirectory);
        return AppBuilder.Configure(createApp)
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = true })
            .StartWithClassicDesktopLifetime([]);
    }

    private static void StartCloseWatcher(string controlDirectory) =>
        new Thread(() =>
        {
            WaitForMarker(controlDirectory, "close");
            Dispatcher.UIThread.Post(() =>
            {
                (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow?.Close();
                Mark(controlDirectory, "close-posted");
            });
        })
        { IsBackground = true }.Start();

    private static void Mark(string controlDirectory, string name) =>
        File.WriteAllText(Path.Combine(controlDirectory, name), string.Empty);

    private static void WaitForMarker(string controlDirectory, string name)
    {
        var path = Path.Combine(controlDirectory, name);
        var deadline = DateTime.UtcNow + MarkerTimeout;
        while (!File.Exists(path))
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Marker '{name}' was not created.");
            }

            Thread.Sleep(25);
        }
    }

    private sealed class EventLog(string path)
    {
        private readonly object gate = new();

        public ILogger<T> For<T>() => new Writer<T>(this);

        private void Append(int id)
        {
            lock (gate)
            {
                File.AppendAllText(path, id + Environment.NewLine);
            }
        }

        private sealed class Writer<T>(EventLog owner) : ILogger<T>
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter) => owner.Append(eventId.Id);
        }
    }
}
