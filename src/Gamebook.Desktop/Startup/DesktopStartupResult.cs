using Gamebook.UI.Windowing;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Desktop.Startup;

internal abstract record DesktopStartupResult<TWindow>
{
    private DesktopStartupResult()
    {
    }

    public sealed record Ready(ServiceProvider ServiceProvider, ServiceProviderHost ServiceProviderHost, TWindow Window) : DesktopStartupResult<TWindow>;

    public sealed record Failed(string Message) : DesktopStartupResult<TWindow>;
}
