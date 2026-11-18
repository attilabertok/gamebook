using Avalonia.Controls;
using Gamebook.UI.Dialogs;

namespace Gamebook.Editor.Views;

public partial class ConfirmationDialog : Gamebook.UI.Dialogs.ConfirmationDialog
{
    public ConfirmationDialog()
    {
        InitializeComponent();
    }

    public ConfirmationDialog(string title, string message, string confirmationText, ConfirmationDefaultAction defaultAction = ConfirmationDefaultAction.Cancel)
        : this()
    {
        Configure(new ConfirmationRequest(title, message, confirmationText, "Cancel", defaultAction));
    }

    internal async Task<bool> ShowDialogAsync(Window owner, CancellationToken ct) =>
        await new DialogHost().ShowConfirmationAsync(this, owner, ct) == ConfirmationResult.Confirmed;
}
