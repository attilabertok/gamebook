using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI.Operations;

public sealed partial class UiOperationRunner
{
    private readonly ILogger<UiOperationRunner> logger = logger ?? NullLogger<UiOperationRunner>.Instance;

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

    private static Dictionary<string, object> CreateOperationContext(Activity activity, string operationName) => new()
    {
        ["OperationId"] = activity.TraceId.ToString(),
        ["OperationName"] = operationName,
    };

    private void LogOperationFailure(Exception exception, string operationName)
    {
        if (OperationFailureLogging.Describe(exception) is { } failureKind)
        {
            LogOperationRejected(operationName, failureKind);
            return;
        }

        LogUnexpectedOperationFailure(exception, operationName);
    }

    [LoggerMessage(EventId = 2001, Level = LogLevel.Debug, Message = "UI callback {OperationName} returned in {ElapsedMilliseconds} ms")]
    private partial void LogCallbackReturned(string operationName, double elapsedMilliseconds);

    [LoggerMessage(EventId = 2002, Level = LogLevel.Debug, Message = "UI operation {OperationName} cancelled")]
    private partial void LogOperationCancelled(string operationName);

    [LoggerMessage(EventId = 2003, Level = LogLevel.Warning, Message = "UI operation {OperationName} rejected: {FailureKind}")]
    private partial void LogOperationRejected(string operationName, string failureKind);

    [LoggerMessage(EventId = 2004, Level = LogLevel.Error, Message = "UI operation {OperationName} failed")]
    private partial void LogUnexpectedOperationFailure(Exception exception, string operationName);
}
