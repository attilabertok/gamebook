using Avalonia.Controls;
using Gamebook.UI.Dialogs;

namespace Gamebook.Editor.Views;

public sealed class EditorErrorDialog : MessageDialog
{
    public Task ShowAsync(Window? owner, string message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ct.ThrowIfCancellationRequested();
        Configure(new MessageRequest("Editor error", message, "OK"));
        return new DialogHost().ShowMessageAsync(this, owner, ct);
    }
}
