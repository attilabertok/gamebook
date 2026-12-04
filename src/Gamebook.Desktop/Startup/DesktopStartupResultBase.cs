using Gamebook.UI.Windowing;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Desktop.Startup;

internal abstract record DesktopStartupResultBase<TWindow>
{
    private DesktopStartupResultBase()
    {
    }

    public sealed record Ready(ServiceProvider ServiceProvider, ServiceProviderHost ServiceProviderHost, TWindow Window) : DesktopStartupResultBase<TWindow>;

    public sealed record Failed(string Message) : DesktopStartupResultBase<TWindow>;
}
