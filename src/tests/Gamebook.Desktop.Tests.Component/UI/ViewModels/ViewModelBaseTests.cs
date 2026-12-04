using System.ComponentModel;
using FluentAssertions;
using Gamebook.Editor.Characters;
using Gamebook.UI.ViewModels;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Component.UI.ViewModels;

public sealed class ViewModelBaseTests
{
    [Fact]
    public void Shared_base_exposes_property_changing_notifications()
    {
        var viewModel = new TestViewModel();

        ((object)viewModel).Should().BeAssignableTo<INotifyPropertyChanging>();
    }

    [Fact]
    public void Character_item_uses_the_shared_view_model_base()
    {
        typeof(CharacterItemViewModel).Should().BeDerivedFrom<ViewModelBase<CharacterItemViewModel>>();
    }

    [Fact]
    public void Shared_base_logs_before_raising_property_changed()
    {
        var events = new List<string>();
        var viewModel = new TestViewModel(new RecordingLogger(events));
        viewModel.PropertyChanged += (_, e) => events.Add($"changed:{e.PropertyName}");

        viewModel.Notify();

        events.Should().Equal("log:Property changed: Example", "changed:Example");
    }

    private sealed class TestViewModel(ILogger<TestViewModel>? logger = null) : ViewModelBase<TestViewModel>(logger)
    {
        public void Notify() => OnPropertyChanged("Example");
    }

    private sealed class RecordingLogger(List<string> events) : ILogger<TestViewModel>
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => events.Add($"log:{formatter(state, exception)}");
    }
}
