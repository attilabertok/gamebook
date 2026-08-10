using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Gamebook.Application;

namespace Gamebook.Desktop;

public partial class App : Avalonia.Application
{
    private readonly Dictionary<Window, DesktopServiceProviderHost> _serviceProviderHosts = [];
    private readonly Dictionary<Window, TaskCompletionSource> _windowClosedCompletions = [];
    private readonly HashSet<Window> _replacementWindows = [];
    private Window? _activeWindow;
    private SessionRootSwitchCoordinator<WindowRoot>? _rootSwitcher;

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
                _rootSwitcher = new SessionRootSwitchCoordinator<WindowRoot>(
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
        _serviceProviderHosts.Add(window, serviceProviderHost);
        _activeWindow = window;
        desktop.MainWindow = window;
        window.Closed += OnMainWindowClosed;
        _windowClosedCompletions.Add(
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

        var rootSwitcher = _rootSwitcher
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
        if (!_windowClosedCompletions.TryGetValue(root.Window, out var closedCompletion))
        {
            throw new InvalidOperationException("The active database window is not registered.");
        }

        _replacementWindows.Add(root.Window);

        try
        {
            root.Window.Close();
        }
        catch
        {
            _replacementWindows.Remove(root.Window);
            throw;
        }

        return closedCompletion.Task;
    }

    private async ValueTask DisposeCandidateRootAsync(WindowRoot root)
    {
        root.Window.Closed -= OnMainWindowClosed;
        _serviceProviderHosts.Remove(root.Window);
        _windowClosedCompletions.Remove(root.Window);

        if (ReferenceEquals(_activeWindow, root.Window))
        {
            _activeWindow = null;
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

        var wasReplacement = _replacementWindows.Remove(window);
        var closesActiveWindow = ReferenceEquals(_activeWindow, window);
        if (closesActiveWindow)
        {
            _activeWindow = null;
        }

        _windowClosedCompletions.Remove(window, out var closedCompletion);
        var exitCode = 0;

        try
        {
            if (_serviceProviderHosts.Remove(window, out var serviceProviderHost))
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