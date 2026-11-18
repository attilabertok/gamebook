namespace Gamebook.UI.Operations;

public sealed class UiOperationRunner(Func<string, CancellationToken, Task> presentErrorAsync)
{
    private readonly Func<string, CancellationToken, Task> presentErrorAsync =
        presentErrorAsync ?? throw new ArgumentNullException(nameof(presentErrorAsync));

    public async Task<UiOperationOutcome> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(operation);
        try
        {
            await operation(ct);
            return UiOperationOutcome.Completed;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return UiOperationOutcome.Cancelled;
        }
        catch (Exception exception)
        {
            return await PresentFailureAsync(exception, onFailure, ct);
        }
    }

    private async Task<UiOperationOutcome> PresentFailureAsync(
        Exception exception,
        Func<CancellationToken, Task>? onFailure,
        CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
        {
            return UiOperationOutcome.Cancelled;
        }

        try
        {
            await presentErrorAsync(exception.GetBaseException().Message, ct);
            if (onFailure is not null)
            {
                await onFailure(ct);
            }

            return UiOperationOutcome.Failed;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return UiOperationOutcome.Cancelled;
        }
    }
}
