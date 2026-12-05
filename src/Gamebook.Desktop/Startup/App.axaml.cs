using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Gamebook.Application.BookSwitching;
using Gamebook.Desktop.Reading;
using Gamebook.UI.Windowing;

namespace Gamebook.Desktop.Startup;

public partial class App : Avalonia.Application
{
    private readonly DesktopComposition composition;
    private readonly Dictionary<Window, ServiceProviderHost> serviceProviderHosts = [];
    private readonly Dictionary<Window, TaskCompletionSource> windowClosedCompletions = [];
    private readonly HashSet<Window> replacementWindows = [];
    private readonly CancellationTokenSource startupCancellation = new();
    private readonly string startupBaseDirectory;
    private readonly TaskCompletionSource startupCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool startupBegun;
    private bool startupWindowRetired;
    private bool shutdownWhenStartupEnds;
    private Window? activeWindow;
    private SessionRootSwitchCoordinator<WindowRoot>? rootSwitcher;

    internal Task StartupTask => startupCompletion.Task;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var startupWindow = CreateStartupProgressWindow();
            desktop.MainWindow = startupWindow;
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            desktop.Exit += (_, _) => CancelPendingStartup();
            startupWindow.Opened += (_, _) => BeginStartup(desktop, startupWindow);
            startupWindow.Closed += (_, _) => OnStartupWindowClosed(desktop);
        }
        else
        {
            startupCompletion.TrySetResult();
        }

        base.OnFrameworkInitializationCompleted();
    }

    internal void CancelPendingStartup()
    {
        startupCancellation.Cancel();
        if (!startupBegun)
        {
            startupCompletion.TrySetResult();
        }
    }

    private static Window CreateStartupProgressWindow() => new()
    {
        Title = "Gamebook Reader",
        Width = 360,
        Height = 120,
        CanResize = false,
        WindowStartupLocation = WindowStartupLocation.CenterScreen,
        Content = new TextBlock
        {
            Text = "Starting Gamebook Reader…",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    // Closing the startup window must not end the process until startup work has been cleaned up.
    private void OnStartupWindowClosed(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (startupWindowRetired)
        {
            return;
        }

        shutdownWhenStartupEnds = true;
        CancelPendingStartup();
        if (!startupBegun)
        {
            desktop.Shutdown();
        }
    }

    private void BeginStartup(IClassicDesktopStyleApplicationLifetime desktop, Window startupWindow)
    {
        if (startupBegun || startupCancellation.IsCancellationRequested)
        {
            return;
        }

        startupBegun = true;
        _ = RunStartupAsync(desktop, startupWindow);
    }

    private async Task RunStartupAsync(IClassicDesktopStyleApplicationLifetime desktop, Window startupWindow)
    {
        try
        {
            await CompleteStartupAsync(desktop, startupWindow);
        }
        catch (Exception exception)
        {
            LogWindowPromotionFailure(exception);
            RetireStartupWindow(startupWindow);
            desktop.Shutdown(1);
        }
        finally
        {
            if (shutdownWhenStartupEnds)
            {
                desktop.Shutdown();
            }

            startupCompletion.TrySetResult();
        }
    }

    private async Task CompleteStartupAsync(IClassicDesktopStyleApplicationLifetime desktop, Window startupWindow)
    {
        DesktopStartupResultBase<Window> startup;
        try
        {
            startup = await composition.StartDefaultBookAsync(startupBaseDirectory, startupCancellation.Token);
        }
        catch (Exception exception)
        {
            startup = new DesktopStartupResultBase<Window>.Failed(exception.GetBaseException().Message);
        }

        if (startupCancellation.IsCancellationRequested)
        {
            if (startup is DesktopStartupResultBase<Window>.Ready cancelled)
            {
                await DiscardReadyWindowAsync(cancelled);
            }

            return;
        }

        if (startup is DesktopStartupResultBase<Window>.Ready ready)
        {
            try
            {
                PromoteStartupWindow(desktop, startupWindow, ready);
                return;
            }
            catch (Exception exception)
            {
                LogWindowPromotionFailure(exception);
                await DiscardReadyWindowAsync(ready);
                startup = new DesktopStartupResultBase<Window>.Failed(exception.GetBaseException().Message);
            }
        }

        ShowStartupFailure(desktop, startupWindow, ((DesktopStartupResultBase<Window>.Failed)startup).Message);
    }

    private void PromoteStartupWindow(
        IClassicDesktopStyleApplicationLifetime desktop,
        Window startupWindow,
        DesktopStartupResultBase<Window>.Ready ready)
    {
        if (ready.Window is not MainWindow window)
        {
            throw new InvalidOperationException(ErrorMessage.TheActiveReaderWindowIsInvalid);
        }

        desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        rootSwitcher = new SessionRootSwitchCoordinator<WindowRoot>(
            ActivateWindow(window, ready.ServiceProviderHost, desktop), new WindowLifecycle(this, desktop));
        startupWindowRetired = true;
        window.Show();
        startupWindow.Close();
        LogWindowReady();
    }

    private void ShowStartupFailure(IClassicDesktopStyleApplicationLifetime desktop, Window startupWindow, string message)
    {
        desktop.ShutdownMode = ShutdownMode.OnLastWindowClose;
        try
        {
            var failureWindow = DesktopComposition.CreateStartupFailureWindow(message);
            desktop.MainWindow = failureWindow;
            failureWindow.Show();
            RetireStartupWindow(startupWindow);
        }
        catch (Exception exception)
        {
            LogWindowPromotionFailure(exception);
            RetireStartupWindow(startupWindow);
            desktop.Shutdown(1);
        }
    }

    private void RetireStartupWindow(Window startupWindow)
    {
        startupWindowRetired = true;
        try
        {
            startupWindow.Close();
        }
        catch (Exception exception)
        {
            LogWindowPromotionFailure(exception);
        }
    }

    private async Task DiscardReadyWindowAsync(DesktopStartupResultBase<Window>.Ready ready)
    {
        var window = ready.Window;
        window.Closed -= OnMainWindowClosed;
        serviceProviderHosts.Remove(window);
        windowClosedCompletions.Remove(window);
        replacementWindows.Remove(window);
        if (ReferenceEquals(activeWindow, window))
        {
            activeWindow = null;
        }

        rootSwitcher = null;

        try
        {
            await ready.ServiceProviderHost.DisposeAsync();
        }
        catch (Exception exception)
        {
            LogShutdownFailure(exception);
        }

        try
        {
            window.Close();
        }
        catch (Exception exception)
        {
            LogShutdownFailure(exception);
        }

        LogStartupDiscarded();
    }

    private async Task<WindowRoot> CreateCandidateRootAsync(
        string databasePath,
        CancellationToken cancellationToken = default)
    {
        var startup = await composition.OpenBookAsync(databasePath, cancellationToken);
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
            _ => CreateCandidateRootAsync(databasePath),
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
