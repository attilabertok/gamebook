using Avalonia.Controls;

namespace Gamebook.UI.Dialogs;

public class MessageDialog : Window
{
    public void Configure(MessageRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Title = request.Title;
        var close = new Button { Content = request.CloseText, IsDefault = true, IsCancel = true };
        close.Click += (_, _) => Close();
        Content = DialogLayout.Create(request.Message, close);
    }
}
