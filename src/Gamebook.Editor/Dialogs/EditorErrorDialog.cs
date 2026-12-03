using Avalonia.Controls;
using Gamebook.UI.Dialogs;

namespace Gamebook.Editor.Dialogs;

public sealed class EditorErrorDialog : MessageDialog
{
    public Task ShowAsync(Window? owner, string message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        cancellationToken.ThrowIfCancellationRequested();
        Configure(new MessageRequest("Editor error", message, "OK"));
        return new DialogHost().ShowMessageAsync(this, owner, cancellationToken);
    }
}
