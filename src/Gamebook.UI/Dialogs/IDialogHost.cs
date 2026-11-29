using Avalonia.Controls;

namespace Gamebook.UI.Dialogs;

public interface IDialogHost
{
    Task<TResult> ShowAsync<TResult>(Window dialog, Window owner, CancellationToken cancellationToken = default);

    Task ShowMessageAsync(Window dialog, Window? owner, CancellationToken cancellationToken = default);

    Task<ConfirmationResult> ShowConfirmationAsync(ConfirmationDialog dialog, Window? owner, CancellationToken cancellationToken = default);
}
