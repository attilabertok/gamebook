using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Gamebook.Editor;

public partial class App : Avalonia.Application
{
    private EditorServiceProviderHost? _serviceProviderHost;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var startup = EditorComposition.CreateStartupResult(AppContext.BaseDirectory);
            _serviceProviderHost = startup.ServiceProviderHost;

            if (_serviceProviderHost is not null
                && startup.Window is MainWindow window)
            {
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                desktop.MainWindow = window;
                window.Closed += OnMainWindowClosed;
            }
            else
            {
                desktop.MainWindow = EditorComposition.CreateStartupFailureWindow(
                    startup.FailureMessage ?? "The editor could not start.");
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private async void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is MainWindow window)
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