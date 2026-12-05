using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Headless;
using Avalonia.Threading;
using Gamebook.Desktop.Startup;
using Gamebook.Editor.Startup;
using Gamebook.Infrastructure.Logging;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.LifetimeHost;

// Runs the real reader or editor App on a real classic desktop lifetime (headless platform) so a parent test can
// observe process-level shutdown. Arguments: reader|editor <control directory>. The parent drives the process by
// creating the "release" and "close" marker files; the host reports progress through marker files and events.log.
// Optional modes: "probe-disposal" registers a provider-owned service whose disposal waits for "probe-release";
// "fail-init" makes initialization throw after release; "hold-disposal" keeps host disposal pending
// (through a tracked window operation) until the "dispose-release" marker exists.
internal static class Program
{
    private static readonly TimeSpan MarkerTimeout = TimeSpan.FromSeconds(60);

    // The progress window is the main window when initialization starts, before any release can replace it.
    private static volatile Avalonia.Controls.Window? startupWindow;

    public static int Main(string[] args)
    {
        var kind = args[0];
        var controlDirectory = args[1];
        var modes = args.Skip(2).ToHashSet();
        var baseDirectory = Path.Combine(controlDirectory, "base");
        Directory.CreateDirectory(baseDirectory);
        var events = new EventLog(Path.Combine(controlDirectory, "events.log"));

        Action<IServiceProvider> initializeDatabase = serviceProvider =>
        {
            startupWindow = Lifetime()?.MainWindow;
            Mark(controlDirectory, "init-started");
            WaitForMarker(controlDirectory, "release");
            if (modes.Contains("fail-init"))
            {
                throw new InvalidOperationException("Simulated initialization failure.");
            }

            if (kind == "reader")
            {
                DesktopComposition.InitializeDatabase(serviceProvider);
            }
            else
            {
                EditorComposition.InitializeDatabase(serviceProvider);
            }

            if (modes.Contains("probe-disposal"))
            {
                // Resolving creates the probe, so the container owns and disposes it with the provider.
                _ = serviceProvider.GetRequiredService<DisposalProbe>();
            }

            if (modes.Contains("hold-disposal"))
            {
                _ = serviceProvider.GetRequiredService<IWindowOperationLifetime>().TrackAsync(token => HoldDisposalAsync(controlDirectory, token));
            }

            Mark(controlDirectory, "init-finished");
        };

        Action<IServiceCollection>? configureServices = modes.Contains("probe-disposal")
            ? services => services.AddSingleton(_ => new DisposalProbe(controlDirectory))
            : null;

        Func<Avalonia.Application> createApp = kind == "reader"
            ? () => new Gamebook.Desktop.Startup.App(
                new DesktopComposition(ApplicationLogHost.Silent, null, initializeDatabase, configureServices),
                events.For<Gamebook.Desktop.Startup.App>(),
                baseDirectory)
            : () => new Gamebook.Editor.Startup.App(
                new EditorComposition(ApplicationLogHost.Silent, null, initializeDatabase, configureServices),
                events.For<Gamebook.Editor.Startup.App>(),
                baseDirectory);

        StartCloseWatcher(controlDirectory);
        return AppBuilder.Configure(createApp)
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = true })
            .AfterSetup(_ => RecordOpenedWindows(controlDirectory))
            .StartWithClassicDesktopLifetime([]);
    }

    // Records every window as it opens, synchronously on the UI thread, independent of the close watcher.
    private static void RecordOpenedWindows(string controlDirectory) =>
        Avalonia.Controls.Window.WindowOpenedEvent.AddClassHandler<Avalonia.Controls.Window>((window, _) =>
            AppendLine(Path.Combine(controlDirectory, "windows.log"), window.GetType().Name));

    private static async Task HoldDisposalAsync(string controlDirectory, CancellationToken shutdownToken)
    {
        await Task.Delay(Timeout.Infinite, shutdownToken).ContinueWith(_ => { }, TaskScheduler.Default);
        Mark(controlDirectory, "dispose-started");
        while (!File.Exists(Path.Combine(controlDirectory, "dispose-release")))
        {
            await Task.Delay(25);
        }
    }

    private static IClassicDesktopStyleApplicationLifetime? Lifetime() =>
        Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;

    // Emulates the user: reports when the displayed window changes, and closes the current window on request.
    private static void StartCloseWatcher(string controlDirectory) =>
        new Thread(() =>
        {
            // Touching the dispatcher before the app is running would bind it to this thread.
            WaitForMarker(controlDirectory, "init-started");
            var reportedChange = false;
            while (!File.Exists(Path.Combine(controlDirectory, "close")))
            {
                Dispatcher.UIThread.Invoke(() =>
                {
                    var current = Lifetime()?.MainWindow;
                    if (!reportedChange && current is { IsVisible: true } && !ReferenceEquals(current, startupWindow))
                    {
                        reportedChange = true;
                        Mark(controlDirectory, "window-changed");
                    }
                });
                Thread.Sleep(25);
            }

            Dispatcher.UIThread.Post(() =>
            {
                Lifetime()?.MainWindow?.Close();
                Mark(controlDirectory, "close-posted");
            });
        })
        { IsBackground = true }.Start();

    private static void AppendLine(string path, string line)
    {
        using var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
        using var writer = new StreamWriter(stream);
        writer.WriteLine(line);
    }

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

    // Disposal completes only after the parent releases it, so the parent can tell that the provider disposal was awaited.
    private sealed class DisposalProbe(string controlDirectory) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            Mark(controlDirectory, "probe-dispose-started");
            while (!File.Exists(Path.Combine(controlDirectory, "probe-release")))
            {
                await Task.Delay(25);
            }

            Mark(controlDirectory, "probe-disposed");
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
                AppendLine(path, id.ToString());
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
