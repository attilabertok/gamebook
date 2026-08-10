using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Gamebook.Desktop;

public partial class App : Avalonia.Application
{
    private readonly Dictionary<Window, DesktopServiceProviderHost> _serviceProviderHosts = [];
    private Window? _activeWindow;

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
                ActivateWindow(window, startup.ServiceProviderHost, desktop);
            }
            else
            {
                desktop.MainWindow = DesktopComposition.CreateStartupFailureWindow(
                    startup.FailureMessage ?? "The reader could not start.");
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void ActivateWindow(
        Window window,
        DesktopServiceProviderHost serviceProviderHost,
        IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (window is MainWindow mainWindow)
        {
            mainWindow.SetDatabaseSwitcher(SwitchToDatabaseAsync);
        }

        _serviceProviderHosts.Add(window, serviceProviderHost);
        _activeWindow = window;
        desktop.MainWindow = window;
        window.Closed += OnMainWindowClosed;
    }

    private async Task SwitchToDatabaseAsync(string databasePath, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var startup = DesktopComposition.CreateOpenedDatabaseStartupResult(databasePath);
        if (startup.ServiceProviderHost is null || startup.Window is null)
        {
            throw new InvalidOperationException(
                startup.FailureMessage ?? "The selected database could not be opened.");
        }

        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            await startup.ServiceProviderHost.DisposeAsync();
            throw new InvalidOperationException("Database switching is not available.");
        }

        var previousWindow = _activeWindow;

        try
        {
            ActivateWindow(startup.Window, startup.ServiceProviderHost, desktop);
            startup.Window.Show();
            previousWindow?.Close();
        }
        catch
        {
            startup.Window.Closed -= OnMainWindowClosed;
            _serviceProviderHosts.Remove(startup.Window);
            if (ReferenceEquals(_activeWindow, startup.Window))
            {
                _activeWindow = previousWindow;
                desktop.MainWindow = previousWindow;
            }

            await startup.ServiceProviderHost.DisposeAsync();
            throw;
        }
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

        var closesActiveWindow = ReferenceEquals(_activeWindow, window);
        if (closesActiveWindow)
        {
            _activeWindow = null;
        }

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
            if (closesActiveWindow)
            {
                desktop.Shutdown(exitCode);
            }
        }
    }
}