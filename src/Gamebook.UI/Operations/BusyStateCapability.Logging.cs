using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI.Operations;

public sealed partial class BusyStateCapability
{
    private readonly ILogger<BusyStateCapability> logger = logger ?? NullLogger<BusyStateCapability>.Instance;

    [LoggerMessage(EventId = 6010, Level = LogLevel.Trace, Message = "{ParentViewModelName} entering busy state. Busy count: {BusyCount}")]
    private partial void LogBusyEntered(string parentViewModelName, int busyCount);

    [LoggerMessage(EventId = 6011, Level = LogLevel.Trace, Message = "{ParentViewModelName} exiting busy state. Busy count: {BusyCount}")]
    private partial void LogBusyExited(string parentViewModelName, int busyCount);
}
