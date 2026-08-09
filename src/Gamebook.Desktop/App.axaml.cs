using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Gamebook.Desktop;

public partial class App : Avalonia.Application
{
    private DesktopServiceProviderHost? _serviceProviderHost;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var startup = DesktopComposition.CreateStartupResult(AppContext.BaseDirectory);
            _serviceProviderHost = startup.ServiceProviderHost;

            if (_serviceProviderHost is not null
                && startup.Window is Window window)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                desktop.MainWindow = window;
                window.Closed += OnMainWindowClosed;
            }
            else
            {
                desktop.MainWindow = DesktopComposition.CreateStartupFailureWindow(
                    startup.FailureMessage ?? "The reader could not start.");
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is Window window)
        {
            window.Closed -= OnMainWindowClosed;
        }

        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            return;
        }

        var exitCode = 0;

        try
        {
            if (_serviceProviderHost is not null)
            {
                await _serviceProviderHost.DisposeAsync();
            }
        }
        catch
        {
            exitCode = 1;
        }
        finally
        {
            _serviceProviderHost = null;
            desktop.Shutdown(exitCode);
        }
    }
}