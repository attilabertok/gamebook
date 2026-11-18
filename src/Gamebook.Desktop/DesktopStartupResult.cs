using Gamebook.UI;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Desktop;

internal sealed record DesktopStartupResult<TWindow>(
    ServiceProvider? ServiceProvider,
    ServiceProviderHost? ServiceProviderHost,
    TWindow? Window,
    string? FailureMessage)
{
    public static DesktopStartupResult<TWindow> Success(
        ServiceProvider serviceProvider,
        ServiceProviderHost serviceProviderHost,
        TWindow window)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(serviceProviderHost);
        return new DesktopStartupResult<TWindow>(serviceProvider, serviceProviderHost, window, null);
    }

    public static DesktopStartupResult<TWindow> Failure(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new DesktopStartupResult<TWindow>(null, null, default, message);
    }
}
