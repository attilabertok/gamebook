using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Gamebook.Application.BookSwitching;
using Gamebook.Editor.Workspace;
using Gamebook.UI.Windowing;

namespace Gamebook.Editor.Startup;

public partial class App : Avalonia.Application
{
    private readonly EditorComposition composition;
    private readonly string startupBaseDirectory;
    private readonly Dictionary<Window, ServiceProviderHost> serviceProviderHosts = [];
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
            var startup = composition.StartDefaultBook(startupBaseDirectory);

            if (startup is EditorStartupResultBase<Window>.Ready { Window: MainWindow window } ready)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                rootSwitcher = new SessionRootSwitchCoordinator<WindowRoot>(
                    ActivateWindow(window, ready.ServiceProviderHost, desktop), new WindowLifecycle(this, desktop));
                LogWindowReady();
            }
            else
            {
                desktop.MainWindow = EditorComposition.CreateStartupFailureWindow(
                    startup is EditorStartupResultBase<Window>.Failed failed ? failed.Message : "The editor could not start.");
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private WindowRoot CreateCandidateRoot(string databasePath)
    {
        var startup = composition.OpenBook(databasePath);
        if (startup is EditorStartupResultBase<MainWindow>.Failed failed)
        {
            throw DescribeStartupFailure(new InvalidOperationException(
                failed.Message));
        }

        var ready = (EditorStartupResultBase<MainWindow>.Ready)startup;
        return new WindowRoot(ready.Window, ready.ServiceProviderHost);
    }

    private WindowRoot ActivateWindow(
        MainWindow window,
        ServiceProviderHost serviceProviderHost,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        window.SetDatabaseSwitcher((path, ct) => composition.RecentBooks.ActivateAsync(path, SwitchToDatabaseAsync, ct));
        serviceProviderHosts.Add(window, serviceProviderHost);
        activeWindow = window;
        desktop.MainWindow = window;
        window.Closed += OnMainWindowClosed;
        windowClosedCompletions.Add(
            window,
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

        return new WindowRoot(window, serviceProviderHost);
    }

    private async Task SwitchToDatabaseAsync(string databasePath, CancellationToken cancellationToken = default)
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime)
        {
            throw new InvalidOperationException("Database switching is not available.");
        }

        var rootSwitcher = this.rootSwitcher
            ?? throw new InvalidOperationException("Database switching is not available.");

        await rootSwitcher.SwitchAsync(
            _ => Task.FromResult(CreateCandidateRoot(databasePath)),
            cancellationToken);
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
        catch (Exception exception)
        {
            LogShutdownFailure(exception);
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

    private sealed class WindowLifecycle(App app, IClassicDesktopStyleApplicationLifetime desktop) : ISessionRootLifecycle<WindowRoot>
    {
        public Task PrepareAsync(WindowRoot candidate, CancellationToken cancellationToken = default) =>
            candidate.Window.PrepareForDatabaseReplacementAsync(cancellationToken);

        public Task QuiesceAsync(WindowRoot activeRoot) => app.CloseRootAndWaitAsync(activeRoot);

        public Task PromoteAsync(WindowRoot candidate)
        {
            app.ActivateWindow(candidate.Window, candidate.ServiceProviderHost, desktop);
            candidate.Window.Show();
            app.LogBookActivated(candidate.Window.DatabasePath);
            return Task.CompletedTask;
        }

        public ValueTask DisposeCandidateAsync(WindowRoot candidate) => app.DisposeCandidateRootAsync(candidate);
    }

    private sealed record WindowRoot(MainWindow Window, ServiceProviderHost ServiceProviderHost);
}
