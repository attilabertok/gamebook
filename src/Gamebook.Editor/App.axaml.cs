using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace Gamebook.Editor;

public partial class App : Avalonia.Application
{
    private IDisposable? _serviceProvider;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var startup = EditorComposition.CreateStartupResult(AppContext.BaseDirectory);
            _serviceProvider = startup.ServiceProvider;

            if (startup.Window is MainWindow window)
            {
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

    private void OnMainWindowClosed(object? sender, EventArgs e)
    {
        if (sender is MainWindow window)
        {
            window.Closed -= OnMainWindowClosed;
        }

        _serviceProvider?.Dispose();
        _serviceProvider = null;
    }
}