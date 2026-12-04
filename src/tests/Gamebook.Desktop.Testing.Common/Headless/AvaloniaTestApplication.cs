using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;

namespace Gamebook.Desktop.Testing.Common.Headless;

public sealed class AvaloniaTestApplication : Avalonia.Application
{
    public override void RegisterServices()
    {
        ApplicationLifetime ??= new ClassicDesktopStyleApplicationLifetime { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        base.RegisterServices();
    }
}
