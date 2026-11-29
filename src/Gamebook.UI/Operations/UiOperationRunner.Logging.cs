using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI.Operations;

public sealed partial class UiOperationRunner
{
    private readonly ILogger<UiOperationRunner> logger = logger ?? NullLogger<UiOperationRunner>.Instance;

    public partial Task<UiOperationOutcome> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        [CallerMemberName] string operationName = "",
        CancellationToken cancellationToken = default);

    private OperationLogContext BeginOperationLogging(string operationName)
    {
        var activity = new Activity("Gamebook.UiOperation").SetIdFormat(ActivityIdFormat.W3C).Start();
        var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["OperationId"] = activity.TraceId.ToString(),
            ["OperationName"] = operationName,
        });
        return new OperationLogContext(activity, scope, Stopwatch.StartNew());
    }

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

    private sealed class OperationLogContext(Activity activity, IDisposable? scope, Stopwatch clock) : IDisposable
    {
        public double ElapsedMilliseconds => clock.Elapsed.TotalMilliseconds;

        public void Dispose()
        {
            scope?.Dispose();
            activity.Dispose();
        }
    }
}
