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
// "hold-disposal" keeps host disposal pending (through a tracked window operation) until the
// "dispose-release" marker exists. "marker-timeout=<seconds>" bounds the host lifetime (a watchdog exits with code 3); the parent passes a value\n// beyond its own deadline so that the parent, not this host, decides and reports a stalled run. The host writes\n// "close-processed" once the main window close request has been handled, so the parent can tell a close-driven exit.
internal static class Program
{
    private const int WatchdogExitCode = 3;
    private static TimeSpan markerTimeout = TimeSpan.FromMinutes(5);

    public static int Main(string[] args)
    {
        var kind = args[0];
        var controlDirectory = args[1];
        var modes = args.Skip(2).ToHashSet();
        var timeoutMode = modes.SingleOrDefault(mode => mode.StartsWith("marker-timeout=", StringComparison.Ordinal));
        if (timeoutMode is not null)
        {
            markerTimeout = TimeSpan.FromSeconds(int.Parse(timeoutMode["marker-timeout=".Length..]));
        }

        StartWatchdog();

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
            .StartWithClassicDesktopLifetime([]);
    }

    // Bounds the whole host lifetime, including every wait on the parent, so an orphaned host cannot outlive a dead runner.
    private static void StartWatchdog() =>
        new Thread(() =>
        {
            Thread.Sleep(markerTimeout);
            Environment.Exit(WatchdogExitCode);
        })
        { IsBackground = true }.Start();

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

    // Emulates the user closing the ready window on request.
    private static void StartCloseWatcher(string controlDirectory) =>
        new Thread(() =>
        {
            // Touching the dispatcher before the app is running would bind it to this thread.
            WaitForMarker(controlDirectory, "init-started");
            while (!File.Exists(Path.Combine(controlDirectory, "close")))
            {
                Thread.Sleep(25);
            }

            Dispatcher.UIThread.Post(() =>
            {
                var window = Lifetime()?.MainWindow;
                if (window is not null)
                {
                    window.Close();
                    Mark(controlDirectory, "close-processed");
                }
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
        var deadline = DateTime.UtcNow + markerTimeout;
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
