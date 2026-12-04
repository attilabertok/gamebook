using Gamebook.UI.Windowing;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Editor.Startup;

public abstract record EditorStartupResultBase<TWindow>
{
    private EditorStartupResultBase()
    {
    }

    public sealed record Ready(ServiceProvider ServiceProvider, ServiceProviderHost ServiceProviderHost, TWindow Window) : EditorStartupResultBase<TWindow>;

    public sealed record Failed(string Message) : EditorStartupResultBase<TWindow>;
}
