using Gamebook.Editor.Services;

namespace Gamebook.Editor;

public sealed class UiOperationGuard(IDialogService dialogService)
{
    private readonly IDialogService _dialogService =
        dialogService ?? throw new ArgumentNullException(nameof(dialogService));

    public async Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);

        try
        {
            await operation(cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception exception)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            try
            {
                await _dialogService.ShowErrorAsync(exception.GetBaseException().Message, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            return false;
        }
    }
}
