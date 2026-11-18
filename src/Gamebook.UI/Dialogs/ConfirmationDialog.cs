using Avalonia.Controls;

namespace Gamebook.UI.Dialogs;

public class ConfirmationDialog : Window
{
    private Button? defaultButton;

    public ConfirmationResult Result { get; private set; }

    public void Configure(ConfirmationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Title = request.Title;
        Result = ConfirmationResult.Cancelled;
        var cancel = new Button { Content = request.CancelText, IsCancel = true, IsDefault = request.DefaultAction == ConfirmationDefaultAction.Cancel };
        var confirm = new Button { Content = request.ConfirmText, IsDefault = request.DefaultAction == ConfirmationDefaultAction.Confirm };
        defaultButton = cancel.IsDefault ? cancel : confirm;
        cancel.Click += (_, _) => Close(ConfirmationResult.Cancelled);
        confirm.Click += (_, _) =>
        {
            Result = ConfirmationResult.Confirmed;
            Close(Result);
        };
        Content = DialogLayout.Create(request.Message, confirm, cancel);
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        defaultButton?.Focus();
    }
}
