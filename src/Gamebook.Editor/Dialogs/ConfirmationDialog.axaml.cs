using Avalonia.Controls;
using Gamebook.UI.Dialogs;

namespace Gamebook.Editor.Dialogs;

public partial class ConfirmationDialog : Gamebook.UI.Dialogs.ConfirmationDialog
{
    public ConfirmationDialog()
    {
        InitializeComponent();
    }

    public ConfirmationDialog(ConfirmationRequest request)
        : this()
    {
        Configure(request);
    }

    internal async Task<bool> ShowDialogAsync(Window owner, CancellationToken cancellationToken = default) =>
        await new DialogHost().ShowConfirmationAsync(this, owner, cancellationToken) == ConfirmationResult.Confirmed;
}
