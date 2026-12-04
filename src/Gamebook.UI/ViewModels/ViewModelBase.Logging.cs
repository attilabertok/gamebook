using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI.ViewModels;

public abstract partial class ViewModelBase<T>
{
    private readonly ILogger<T> logger;

    protected ILogger<T> Logger => logger;

    [LoggerMessage(EventId = 6001, Level = LogLevel.Trace, Message = "Property changed: {PropertyName}")]
    protected partial void LogPropertyChangedPropertyName(string? propertyName);

    [LoggerMessage(EventId = 6002, Level = LogLevel.Trace, Message = "Property value changed: {PropertyName}")]
    protected partial void LogPropertyValueChanged(string propertyName);

    private static ILogger<T> ResolveLogger(ILogger<T>? logger) => logger ?? NullLogger<T>.Instance;
}
