using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Gamebook.Application.BookSwitching;
using Gamebook.Desktop.Reading;
using Gamebook.UI.Windowing;

namespace Gamebook.Desktop.Startup;

public partial class App : Avalonia.Application
{
    private readonly DesktopComposition composition;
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

            if (startup is DesktopStartupResultBase<Window>.Ready ready)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                rootSwitcher = new SessionRootSwitchCoordinator<WindowRoot>(
                    ActivateWindow(ready.Window, ready.ServiceProviderHost, desktop), new WindowLifecycle(this, desktop));
                LogWindowReady();
            }
            else if (startup is DesktopStartupResultBase<Window>.Failed failure)
            {
                desktop.MainWindow = DesktopComposition.CreateStartupFailureWindow(
                    failure.Message);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private WindowRoot CreateCandidateRoot(string databasePath)
    {
        var startup = composition.OpenBook(databasePath);
        if (startup is DesktopStartupResultBase<MainWindow>.Failed failure)
        {
            throw DescribeStartupFailure(new InvalidOperationException(failure.Message));
        }

        var ready = (DesktopStartupResultBase<MainWindow>.Ready)startup;
        return new WindowRoot(ready.Window, ready.ServiceProviderHost);
    }

    private WindowRoot ActivateWindow(
        Window window,
        ServiceProviderHost serviceProviderHost,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (window is not MainWindow mainWindow)
        {
            throw new InvalidOperationException(ErrorMessage.TheActiveReaderWindowIsInvalid);
        }

        mainWindow.SetDatabaseSwitcher((path, ct) => composition.RecentBooks.ActivateAsync(path, SwitchToDatabaseAsync, ct));
        serviceProviderHosts.Add(window, serviceProviderHost);
        activeWindow = window;
        desktop.MainWindow = window;
        window.Closed += OnMainWindowClosed;
        windowClosedCompletions.Add(
            window,
            new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously));

        return new WindowRoot(mainWindow, serviceProviderHost);
    }

    private async Task SwitchToDatabaseAsync(string databasePath, CancellationToken cancellationToken = default)
    {
        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime)
        {
            throw new InvalidOperationException(ErrorMessage.DatabaseSwitchingIsNotAvailable);
        }

        var rootSwitcher = this.rootSwitcher
            ?? throw new InvalidOperationException(ErrorMessage.DatabaseSwitchingIsNotAvailable);

        await rootSwitcher.SwitchAsync(
            _ => Task.FromResult(CreateCandidateRoot(databasePath)),
            cancellationToken);
    }

    private Task CloseRootAndWaitAsync(WindowRoot root)
    {
        if (!windowClosedCompletions.TryGetValue(root.Window, out var closedCompletion))
        {
            throw new InvalidOperationException(ErrorMessage.TheActiveDatabaseWindowIsNotRegistered);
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
            app.LogBookActivated(candidate.Window.Session.DatabasePath);
            return Task.CompletedTask;
        }

        public ValueTask DisposeCandidateAsync(WindowRoot candidate) => app.DisposeCandidateRootAsync(candidate);
    }

    private sealed record WindowRoot(MainWindow Window, ServiceProviderHost ServiceProviderHost);
}
