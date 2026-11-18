using Avalonia.Controls;

namespace Gamebook.UI.Dialogs;

public interface IWindowFactory
{
    T Create<T>()
        where T : Window, new();
}
