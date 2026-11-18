using System.Diagnostics;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Services;

public sealed partial class ReaderActions
{
    [LoggerMessage(EventId = 3010, Level = LogLevel.Information, Message = "Reader action {ReaderAction} finished: {Outcome}")]
    private static partial void ActionFinished(ILogger logger, ReaderActionKind readerAction, UiOperationOutcome outcome);

    [LoggerMessage(EventId = 3011, Level = LogLevel.Debug, Message = "Reader action {ReaderAction} cancelled")]
    private static partial void ActionCancelled(ILogger logger, ReaderActionKind readerAction);

    private ActionLogScope BeginActionLogging(ReaderActionKind kind)
    {
        var activity = new Activity("Gamebook.ReaderAction").SetIdFormat(ActivityIdFormat.W3C).Start();
        return new ActionLogScope(activity, Logger.BeginScope(new Dictionary<string, object?>
        {
            ["OperationId"] = activity.TraceId.ToString(),
            ["ReaderAction"] = kind,
        }));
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

    private sealed class ActionLogScope(Activity activity, IDisposable? scope) : IDisposable
    {
        public void Dispose()
        {
            scope?.Dispose();
            activity.Dispose();
        }
    }
}
