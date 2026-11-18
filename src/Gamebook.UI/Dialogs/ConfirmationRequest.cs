namespace Gamebook.UI.Dialogs;

public sealed record ConfirmationRequest(
    string Title,
    string Message,
    string ConfirmText,
    string CancelText,
    ConfirmationDefaultAction DefaultAction = ConfirmationDefaultAction.Cancel);
