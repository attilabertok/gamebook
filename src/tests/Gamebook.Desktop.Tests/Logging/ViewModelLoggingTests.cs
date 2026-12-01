using AutoFixture;
using FluentAssertions;
using GameBook.Testing.Common;
using Gamebook.UI;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Logging;

[Trait("Category", "Component")]
public sealed class ViewModelLoggingTests
{
    [Fact]
    public void Property_notifications_are_trace_diagnostics()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<TestViewModel>();
        fixture.Inject<ILogger<TestViewModel>>(logger);
        var model = fixture.Create<TestViewModel>();
        var property = fixture.Create<string>();

        model.Notify(property);

        logger.Events.Should().ContainSingle().Which.Level.Should().Be(LogLevel.Trace);
        logger.Events.Single().Properties["PropertyName"].Should().Be(property);
    }

    [Fact]
    public void Value_changes_record_only_the_property_name()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<TestViewModel>();
        fixture.Inject<ILogger<TestViewModel>>(logger);
        var model = fixture.Create<TestViewModel>();
        var property = fixture.Create<string>();

        model.Change(property);

        var entry = logger.Events.Should().ContainSingle().Which;
        entry.Properties["PropertyName"].Should().Be(property);
        entry.Properties.Keys.Should().NotContain("OldValue").And.NotContain("NewValue");
    }

    [Fact]
    public void Disabled_diagnostics_skip_value_change_events()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<TestViewModel>(LogLevel.Information);
        fixture.Inject<ILogger<TestViewModel>>(logger);
        var model = fixture.Create<TestViewModel>();
        var property = fixture.Create<string>();

        model.Change(property);

        logger.Events.Should().BeEmpty();
    }

    public sealed class TestViewModel(ILogger<TestViewModel>? logger = null) : ViewModelBase<TestViewModel>(logger)
    {
        public void Notify(string property) => OnPropertyChanged(property);

        public void Change(string property) => LogPropertyValueChanged(property);
    }
}
