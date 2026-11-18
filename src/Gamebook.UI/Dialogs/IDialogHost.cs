using Avalonia.Controls;

namespace Gamebook.UI.Dialogs;

public interface IDialogHost
{
    Task<TResult> ShowAsync<TResult>(Window dialog, Window owner, CancellationToken ct);

    Task ShowMessageAsync(Window dialog, Window? owner, CancellationToken ct);

    Task<ConfirmationResult> ShowConfirmationAsync(ConfirmationDialog dialog, Window? owner, CancellationToken ct);
}
