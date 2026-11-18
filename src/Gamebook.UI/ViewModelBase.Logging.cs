using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI;

public abstract partial class ViewModelBase<T>
{
    private readonly ILogger<T> logger;

    protected ILogger<T> Logger => logger;

    protected void LogValueChanged<TValue>(string propertyName, TValue? oldValue, TValue? newValue, Func<TValue?, string>? formatter = null) =>
        LogPropertyValueChanged(propertyName);

    [LoggerMessage(EventId = 6001, Level = LogLevel.Trace, Message = "Property changed: {PropertyName}")]
    protected partial void LogPropertyChangedPropertyName(string? propertyName);

    private static ILogger<T> ResolveLogger(ILogger<T>? logger) => logger ?? NullLogger<T>.Instance;

    [LoggerMessage(EventId = 6002, Level = LogLevel.Trace, Message = "Property value changed: {PropertyName}")]
    private partial void LogPropertyValueChanged(string propertyName);
}
