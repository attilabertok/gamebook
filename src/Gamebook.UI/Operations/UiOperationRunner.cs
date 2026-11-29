using Microsoft.Extensions.Logging;

namespace Gamebook.UI.Operations;

public sealed partial class UiOperationRunner(Func<string, CancellationToken, Task> presentErrorAsync, ILogger<UiOperationRunner>? logger = null)
{
    private readonly Func<string, CancellationToken, Task> presentErrorAsync =
        presentErrorAsync ?? throw new ArgumentNullException(nameof(presentErrorAsync));

    public async partial Task<UiOperationOutcome> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure,
        string operationName,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(operation);
        using var logging = BeginOperationLogging(operationName);
        try
        {
            await operation(cancellationToken);
            LogCallbackReturned(operationName, logging.ElapsedMilliseconds);
            return UiOperationOutcome.Completed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            LogOperationCancelled(operationName);
            return UiOperationOutcome.Cancelled;
        }
        catch (Exception exception)
        {
            LogOperationFailure(exception, operationName);
            return await PresentFailureAsync(exception, onFailure, cancellationToken);
        }
    }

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
