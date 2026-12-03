using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;

namespace Gamebook.UI.Operations;

public sealed partial class UiOperationRunner(Func<string, CancellationToken, Task> presentErrorAsync, ILogger<UiOperationRunner>? logger = null)
{
    private readonly Func<string, CancellationToken, Task> presentErrorAsync =
        presentErrorAsync ?? throw new ArgumentNullException(nameof(presentErrorAsync));

    public static UiOperationRunner Create(Func<string, CancellationToken, Task> presentErrorAsync, ILoggerFactory? loggerFactory) =>
        new(presentErrorAsync, loggerFactory?.CreateLogger<UiOperationRunner>());

    public async Task<UiOperationOutcome> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        [CallerMemberName] string operationName = "",
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        using var activity = new Activity("Gamebook.UiOperation").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var scope = logger.BeginScope(CreateOperationContext(activity, operationName));
        var start = Stopwatch.GetTimestamp();
        try
        {
            await operation(cancellationToken);
            LogCallbackReturned(operationName, Stopwatch.GetElapsedTime(start).TotalMilliseconds);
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
