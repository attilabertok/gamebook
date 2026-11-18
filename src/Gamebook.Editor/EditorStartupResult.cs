using Gamebook.UI;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Editor;

public sealed record EditorStartupResult<TWindow>(
    ServiceProvider? ServiceProvider,
    ServiceProviderHost? ServiceProviderHost,
    TWindow? Window,
    string? FailureMessage)
{
    public bool Succeeded => ServiceProviderHost is not null;

    public static EditorStartupResult<TWindow> Success(
        ServiceProvider serviceProvider,
        ServiceProviderHost serviceProviderHost,
        TWindow window)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(serviceProviderHost);
        return new EditorStartupResult<TWindow>(serviceProvider, serviceProviderHost, window, null);
    }

    public static EditorStartupResult<TWindow> Failure(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new EditorStartupResult<TWindow>(null, null, default, message);
    }
}
