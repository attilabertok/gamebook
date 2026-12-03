using System.Diagnostics;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Navigation;

public sealed partial class ReaderActions
{
    [LoggerMessage(EventId = 3010, Level = LogLevel.Information, Message = "Reader action {ReaderAction} finished: {Outcome}")]
    private static partial void ActionFinished(ILogger logger, ReaderActionKind readerAction, UiOperationOutcome outcome);

    [LoggerMessage(EventId = 3011, Level = LogLevel.Debug, Message = "Reader action {ReaderAction} cancelled")]
    private static partial void ActionCancelled(ILogger logger, ReaderActionKind readerAction);

    private static Dictionary<string, object> CreateActionContext(Activity activity, ReaderActionKind kind) => new()
    {
        ["OperationId"] = activity.TraceId.ToString(),
        ["ReaderAction"] = kind,
    };

    private async Task<UiOperationOutcome> ExecuteInActionScopeAsync(
        ReaderActionKind kind,
        Func<CancellationToken, Task<UiOperationOutcome>> operation,
        CancellationToken cancellationToken)
    {
        using var activity = new Activity("Gamebook.ReaderAction").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var scope = Logger.BeginScope(CreateActionContext(activity, kind));
        return await ExecuteAsync(kind, operation, cancellationToken);
    }

    private void LogActionFinished(ReaderActionKind action, UiOperationOutcome outcome)
    {
        if (outcome == UiOperationOutcome.Cancelled)
        {
            ActionCancelled(Logger, action);
            return;
        }

        ActionFinished(Logger, action, outcome);
    }
}
