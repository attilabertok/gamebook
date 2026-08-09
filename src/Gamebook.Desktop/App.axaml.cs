using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Desktop;

public partial class App : Avalonia.Application
{
    private ServiceProvider? _serviceProvider;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var startup = DesktopComposition.CreateStartupResult(AppContext.BaseDirectory);
            _serviceProvider = startup.ServiceProvider;

            if (_serviceProvider is not null)
            {
                desktop.MainWindow = startup.Window;
                desktop.Exit += OnDesktopExit;
            }
            else
            {
                desktop.MainWindow = DesktopComposition.CreateStartupFailureWindow(
                    startup.FailureMessage ?? "The reader could not start.");
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void OnDesktopExit(object? sender, ControlledApplicationLifetimeExitEventArgs e)
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.Exit -= OnDesktopExit;
        }

        _serviceProvider?.Dispose();
        _serviceProvider = null;
    }
}