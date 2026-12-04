using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Extensions.Logging;

namespace Gamebook.UI.ViewModels;

public abstract partial class ViewModelBase<T> : ObservableObject
{
    protected ViewModelBase(ILogger<T>? logger = null)
    {
        this.logger = ResolveLogger(logger);
    }

    protected override void OnPropertyChanged(PropertyChangedEventArgs e)
    {
        LogPropertyChangedPropertyName(e.PropertyName);
        base.OnPropertyChanged(e);
    }
}
