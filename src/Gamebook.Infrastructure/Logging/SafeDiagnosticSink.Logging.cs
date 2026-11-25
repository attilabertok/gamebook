using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;

namespace Gamebook.Infrastructure.Logging;

public sealed class SafeDiagnosticSink(ILogger target) : ILogEventSink, IDisposable
{
    private const string RedactedValue = "[redacted]";
    private static readonly MessageTemplate ExternalEventTemplate = new MessageTemplateParser().Parse("External diagnostic event");
    private static readonly HashSet<string> MetadataProperties = new(StringComparer.Ordinal)
    {
        "Application", "ApplicationVersion", "SessionId", "BookId", "TargetBookId",
        "OperationId", "OperationName", "ReaderAction", "Outcome", "EntryKey", "ParagraphCount",
        "ChoiceCount", "FailureKind", "DatabaseOperation", "DatabaseErrorCode", "ElapsedMilliseconds",
        "ParentViewModelName", "BusyCount", "PropertyName", "FlagName", "SourceContext", "IsTerminating",
    };

    private static readonly HashSet<string> HostTemplates = new(StringComparer.Ordinal)
    {
        "Application starting", "Application shutting down", "Application terminated unexpectedly",
        "Unobserved background task failed", "Unhandled process exception; terminating: {IsTerminating}",
    };

    private static readonly HashSet<string> ApplicationMetadata = new(StringComparer.Ordinal)
    {
        "Application", "ApplicationVersion", "SessionId", "BookId", "SourceContext",
    };

    public void Emit(LogEvent logEvent)
    {
        var isReviewedEvent = IsApplicationEvent(logEvent);
        var properties = logEvent.Properties.Where(property => property.Key != "ExceptionType")
            .Select(property => isReviewedEvent ? Project(property.Key, property.Value) : ProjectExternal(property.Key, property.Value)).ToList();
        if (logEvent.Exception is { } exception)
        {
            properties.Add(new LogEventProperty("ExceptionType", new ScalarValue(exception.GetType().FullName)));
        }

        target.Write(new LogEvent(
            logEvent.Timestamp,
            logEvent.Level,
            logEvent.Exception is { } failure ? ExceptionSnapshot.Create(failure) : null,
            isReviewedEvent ? logEvent.MessageTemplate : ExternalEventTemplate,
            properties,
            logEvent.TraceId ?? default,
            logEvent.SpanId ?? default));
    }

    public void Dispose() => (target as IDisposable)?.Dispose();

    private static LogEventProperty Project(string name, LogEventPropertyValue value)
    {
        var projected = name == "EventId" ? ProjectEventId(value)
            : MetadataProperties.Contains(name) && value is ScalarValue ? value
            : new ScalarValue(RedactedValue);
        return new LogEventProperty(name, projected);
    }

    private static LogEventPropertyValue ProjectEventId(LogEventPropertyValue value) => value is StructureValue structure
        ? new StructureValue(structure.Properties.Where(property => property.Name == "Id" && property.Value is ScalarValue { Value: int }))
        : new ScalarValue(RedactedValue);

    private static LogEventProperty ProjectExternal(string name, LogEventPropertyValue value) =>
        ApplicationMetadata.Contains(name) || name == "EventId" ? Project(name, value) : new LogEventProperty(name, new ScalarValue(RedactedValue));

    private static bool IsApplicationEvent(LogEvent logEvent) =>
        HostTemplates.Contains(logEvent.MessageTemplate.Text) || HasApplicationEventId(logEvent);

    private static bool HasApplicationEventId(LogEvent logEvent) =>
        logEvent.Properties.TryGetValue("SourceContext", out var source)
        && source is ScalarValue { Value: string category }
        && (category.StartsWith("Gamebook.", StringComparison.Ordinal) || category.StartsWith("GameBook.", StringComparison.Ordinal))
        && logEvent.Properties.TryGetValue("EventId", out var eventId)
        && eventId is StructureValue structure
        && structure.Properties.Any(property => property.Name == "Id" && property.Value is ScalarValue { Value: int id } && DiagnosticEventCatalog.Contains(id, logEvent.MessageTemplate.Text));
}
