using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Logging;

internal sealed record RecordedLog(
    LogLevel Level,
    EventId EventId,
    string Message,
    IReadOnlyDictionary<string, object?> Properties,
    IReadOnlyDictionary<string, object?> Context,
    Exception? Exception);
