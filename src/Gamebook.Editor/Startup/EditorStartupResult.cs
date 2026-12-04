using Gamebook.UI.Windowing;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Editor.Startup;

public abstract record EditorStartupResult<TWindow>
{
    private EditorStartupResult()
    {
    }

    public sealed record Ready(ServiceProvider ServiceProvider, ServiceProviderHost ServiceProviderHost, TWindow Window) : EditorStartupResult<TWindow>;

    public sealed record Failed(string Message) : EditorStartupResult<TWindow>;
}
