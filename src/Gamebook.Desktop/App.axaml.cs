using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Gamebook.Desktop;

public partial class App : Avalonia.Application
{
    private readonly Dictionary<Window, DesktopServiceProviderHost> serviceProviderHosts = [];
    private readonly Dictionary<Window, TaskCompletionSource> windowClosedCompletions = [];
    private readonly HashSet<Window> replacementWindows = [];
    private Window? activeWindow;
    private SessionRootSwitchCoordinator<WindowRoot>? rootSwitcher;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var startup = DesktopComposition.CreateStartupResult(AppContext.BaseDirectory);

            if (startup.ServiceProviderHost is not null
                && startup.Window is Window window)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                rootSwitcher = new SessionRootSwitchCoordinator<WindowRoot>(
                    ActivateWindow(window, startup.ServiceProviderHost, desktop));
            }
            else
            {
                desktop.MainWindow = DesktopComposition.CreateStartupFailureWindow(
                    startup.FailureMessage ?? "The reader could not start.");
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private WindowRoot ActivateWindow(
        Window window,
        DesktopServiceProviderHost serviceProviderHost,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (window is not MainWindow mainWindow)
        {
            throw new InvalidOperationException("The active reader window is invalid.");
        }

        mainWindow.SetDatabaseSwitcher(SwitchToDatabaseAsync);
        serviceProviderHosts.Add(window, serviceProviderHost);
        activeWindow = window;
        desktop.MainWindow = window;
        window.Closed += OnMainWindowClosed;
        windowClosedCompletions.Add(
            window,
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

        return new WindowRoot(mainWindow, serviceProviderHost);
    }

    private async Task SwitchToDatabaseAsync(string databasePath, CancellationToken ct)
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            throw new InvalidOperationException("Database switching is not available.");
        }

        var rootSwitcher = this.rootSwitcher
            ?? throw new InvalidOperationException("Database switching is not available.");

        await rootSwitcher.SwitchAsync(
            _ => Task.FromResult(CreateCandidateRoot(databasePath)),
            (candidate, initialLoadCt) => candidate.Window.PrepareForDatabaseReplacementAsync(initialLoadCt),
            CloseRootAndWaitAsync,
            candidate =>
            {
                ActivateWindow(candidate.Window, candidate.ServiceProviderHost, desktop);
                candidate.Window.Show();
                return Task.CompletedTask;
            },
            DisposeCandidateRootAsync,
            ct);
    }

    private static WindowRoot CreateCandidateRoot(string databasePath)
    {
        var startup = DesktopComposition.CreateOpenedDatabaseStartupResult(databasePath);
        if (startup.ServiceProviderHost is null || startup.Window is null)
        {
            throw new InvalidOperationException(
                startup.FailureMessage ?? "The selected database could not be opened.");
        }

        return new WindowRoot(startup.Window, startup.ServiceProviderHost);
    }

    private Task CloseRootAndWaitAsync(WindowRoot root)
    {
        if (!windowClosedCompletions.TryGetValue(root.Window, out var closedCompletion))
        {
            throw new InvalidOperationException("The active database window is not registered.");
        }

        replacementWindows.Add(root.Window);

        try
        {
            root.Window.Close();
        }
        catch
        {
            replacementWindows.Remove(root.Window);
            throw;
        }

        return closedCompletion.Task;
    }

    private async ValueTask DisposeCandidateRootAsync(WindowRoot root)
    {
        root.Window.Closed -= OnMainWindowClosed;
        serviceProviderHosts.Remove(root.Window);
        windowClosedCompletions.Remove(root.Window);

        if (ReferenceEquals(activeWindow, root.Window))
        {
            activeWindow = null;
        }

        await root.ServiceProviderHost.DisposeAsync();
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is not Window window)
        {
            return;
        }

        window.Closed -= OnMainWindowClosed;

        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return;
        }

        var wasReplacement = replacementWindows.Remove(window);
        var closesActiveWindow = ReferenceEquals(activeWindow, window);
        if (closesActiveWindow)
        {
            activeWindow = null;
        }

        windowClosedCompletions.Remove(window, out var closedCompletion);
        var exitCode = 0;

        try
        {
            if (serviceProviderHosts.Remove(window, out var serviceProviderHost))
            {
                await serviceProviderHost.DisposeAsync();
            }
        }
        catch
        {
            exitCode = 1;
        }
        finally
        {
            if (closesActiveWindow && !wasReplacement)
            {
                desktop.Shutdown(exitCode);
            }

            closedCompletion?.TrySetResult();
        }
    }

    private sealed record WindowRoot(MainWindow Window, DesktopServiceProviderHost ServiceProviderHost);
}