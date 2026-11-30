using Microsoft.Extensions.Logging;

namespace Gamebook.UI.Operations;

public sealed partial class UiOperationRunner(Func<string, CancellationToken, Task> presentErrorAsync, ILogger<UiOperationRunner>? logger = null)
{
    private readonly Func<string, CancellationToken, Task> presentErrorAsync =
        presentErrorAsync ?? throw new ArgumentNullException(nameof(presentErrorAsync));

    private async Task<UiOperationOutcome> PresentFailureAsync(
        Exception exception,
        Func<CancellationToken, Task>? onFailure,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return UiOperationOutcome.Cancelled;
        }

        try
        {
            await presentErrorAsync(exception.GetBaseException().Message, cancellationToken);
            if (onFailure is not null)
            {
                await onFailure(cancellationToken);
            }

            return UiOperationOutcome.Failed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return UiOperationOutcome.Cancelled;
        }
    }
}
