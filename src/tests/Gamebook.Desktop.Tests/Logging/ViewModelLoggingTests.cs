using AutoFixture;
using FluentAssertions;
using GameBook.Testing.Common;
using Gamebook.UI;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Logging;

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
    public void Value_changes_never_emit_the_old_or_new_payload()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<TestViewModel>();
        fixture.Inject<ILogger<TestViewModel>>(logger);
        var model = fixture.Create<TestViewModel>();
        var before = fixture.Data.Lorem.Paragraph();
        var after = fixture.Data.Lorem.Paragraph();

        model.Change(fixture.Create<string>(), before, after, value => value!);

        var entry = logger.Events.Should().ContainSingle().Which;
        entry.Message.Should().NotContain(before).And.NotContain(after);
        entry.Properties.Keys.Should().NotContain("OldValue").And.NotContain("NewValue");
    }

    [Fact]
    public void Disabled_diagnostics_never_evaluate_a_value_formatter()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<TestViewModel>(LogLevel.Information);
        fixture.Inject<ILogger<TestViewModel>>(logger);
        var model = fixture.Create<TestViewModel>();
        var property = fixture.Create<string>();

        var act = () => model.Change(property, fixture.Create<string>(), fixture.Create<string>(), _ => throw new InvalidOperationException());

        act.Should().NotThrow();
        logger.Events.Should().BeEmpty();
    }

    public sealed class TestViewModel(ILogger<TestViewModel> logger) : ViewModelBase<TestViewModel>(logger)
    {
        public void Notify(string property) => OnPropertyChanged(property);

        public void Change(string property, string before, string after, Func<string?, string> format) => LogValueChanged(property, before, after, format);
    }
}
