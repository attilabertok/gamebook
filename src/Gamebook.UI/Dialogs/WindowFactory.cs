using Avalonia.Controls;
using Gamebook.UI.Windowing;

namespace Gamebook.UI.Dialogs;

public sealed class WindowFactory : IWindowFactory
{
    public T Create<T>()
        where T : Window, new()
    {
        var window = new T();
        WindowSizing.FitToAvailableScreen(window);
        return window;
    }
}
