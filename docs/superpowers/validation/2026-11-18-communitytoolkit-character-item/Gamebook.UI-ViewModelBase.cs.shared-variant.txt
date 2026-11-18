using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using GameBook.Common.Logging;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI;

public abstract partial class ViewModelBase<T> : ObservableObject
{
    private ILogger<T> logger;

    protected ViewModelBase(ILogger<T>? logger)
    {
        this.logger = logger ?? NullLogger<T>.Instance;
    }

    protected ILogger<T> Logger => logger;

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        LogPropertyChangedPropertyName(e.PropertyName);
        base.OnPropertyChanged(e);
    }

    [LoggerMessage(LogLevel.Debug, "Property changed: {PropertyName}")]
    protected partial void LogPropertyChangedPropertyName(string? propertyName);

    protected void LogValueChanged<TValue>(
        string propertyName,
        TValue? oldValue,
        TValue? newValue,
        Func<TValue?, string>? formatter = null)
    {
        formatter ??= (value) => value?.ToString() ?? LogValues.NullValue;
        LogValueChanged(propertyName, formatter(oldValue), formatter(newValue));
    }

    [LoggerMessage(LogLevel.Debug, "Value changed: {PropertyName} from {OldValue} to {NewValue}")]
    private partial void LogValueChanged(string propertyName, string? oldValue, string? newValue);
}
