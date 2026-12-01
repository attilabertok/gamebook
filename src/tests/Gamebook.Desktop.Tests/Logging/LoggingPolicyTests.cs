using System.Reflection;
using AutoFixture;
using FluentAssertions;
using Gamebook.Infrastructure.Logging;
using GameBook.Testing.Common;
using Gamebook.UI.FeatureFlags;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Gamebook.Desktop.Tests.Logging;

[Trait("Category", "Component")]
public sealed class LoggingPolicyTests
{
    [Fact]
    public void Events_identify_application_version_and_process_session()
    {
        var fixture = new GamebookFixture();
        var sink = new RecordingSink();
        var session = fixture.Create<Guid>();
        var version = fixture.Data.System.Semver();
        using var logger = ApplicationLogPolicy.Configure(new LoggerConfiguration(), ApplicationKind.Editor, version, session)
            .WriteTo.Sink(sink).CreateLogger();

        logger.Information("Application ready");

        var entry = sink.Events.Should().ContainSingle().Which;
        entry.Properties["Application"].Should().Be(new ScalarValue("Gamebook.Editor"));
        entry.Properties["ApplicationVersion"].Should().Be(new ScalarValue(version));
        entry.Properties["SessionId"].Should().Be(new ScalarValue(session.ToString("N")));
    }

    [Fact]
    public void Safe_sink_preserves_exception_types_and_frames_but_omits_messages_data_and_sensitive_properties()
    {
        var fixture = new GamebookFixture();
        var secret = fixture.Data.Random.Hash();
        var failure = CaptureFailure(secret);
        failure.Data[fixture.Create<string>()] = secret;
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        using var logger = new LoggerConfiguration().WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();

        logger.Error(failure, "Operation {OperationName} failed with {ConnectionString}", nameof(CaptureFailure), secret);

        var entry = sink.Events.Should().ContainSingle().Which;
        entry.RenderMessage().Should().NotContain(secret);
        entry.Exception!.ToString().Should().NotContain(secret).And.Contain(nameof(InvalidOperationException)).And.Contain(nameof(CaptureFailure));
        entry.Properties["ExceptionType"].Should().Be(new ScalarValue(typeof(InvalidOperationException).FullName));
    }

    [Fact]
    public void Book_context_is_a_stable_fingerprint_instead_of_a_path()
    {
        var fixture = new GamebookFixture();
        var path = Path.Combine(Path.GetTempPath(), fixture.Create<string>(), "book.db");
        var sink = new RecordingSink();
        using var logger = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();

        ApplicationLogPolicy.ForBook(logger, path).Information("Book opened");
        ApplicationLogPolicy.ForBook(logger, path).Information("Book opened");

        sink.Events.Should().HaveCount(2);
        sink.Events.First().Properties["BookId"].Should().Be(sink.Events.Last().Properties["BookId"]);
        sink.Events.First().Properties["BookId"].ToString().Should().NotContain(path);
    }

    [Fact]
    public void Nested_payload_and_secret_properties_are_redacted()
    {
        var fixture = new GamebookFixture();
        var secret = fixture.Data.Random.Hash();
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        using var logger = new LoggerConfiguration().WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();
        var context = new Dictionary<string, object> { ["api_key"] = secret, ["Prose"] = secret };

        logger.Information("Diagnostic context {@Context}", context);

        var entry = sink.Events.Should().ContainSingle().Which;
        entry.RenderMessage().Should().NotContain(secret);
        entry.Properties["Context"].ToString().Should().NotContain(secret);
    }

    [Fact]
    public void Microsoft_logging_scopes_and_arbitrary_reason_values_do_not_expose_authored_text()
    {
        var fixture = new GamebookFixture();
        var secret = fixture.Data.Lorem.Paragraph();
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        using var logger = new LoggerConfiguration().Enrich.FromLogContext().WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();
        using var factory = LoggerFactory.Create(builder => builder.AddSerilog(logger, dispose: false));
        var adapter = factory.CreateLogger("Gamebook.Tests.Privacy");

        using (adapter.BeginScope("Editing {DraftTitle}", secret))
        {
            adapter.LogWarning("Unable to edit {Reason}", secret);
        }

        var entry = sink.Events.Should().ContainSingle().Which;
        entry.RenderMessage().Should().NotContain(secret);
        entry.Properties.Values.Select(value => value.ToString()).Should().NotContain(value => value.Contains(secret, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Application_events_retain_templates_event_ids_and_operation_context_through_the_safe_sink()
    {
        var fixture = new GamebookFixture();
        var failure = new IOException(fixture.Data.Lorem.Sentence());
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        using var logger = new LoggerConfiguration().Enrich.FromLogContext().WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();
        using var factory = LoggerFactory.Create(builder => builder.AddSerilog(logger, dispose: false));
        var runner = new UiOperationRunner((_, _) => Task.CompletedTask, factory.CreateLogger<UiOperationRunner>());

        await runner.RunAsync(_ => throw failure, cancellationToken: TestContext.Current.CancellationToken);

        var entry = sink.Events.Should().ContainSingle().Which;
        entry.MessageTemplate.Text.Should().Contain("{OperationName}");
        entry.Properties["EventId"].Should().BeOfType<StructureValue>().Which.Properties.Should().Contain(property => property.Name == "Id");
        entry.Properties["OperationName"].Should().Be(new ScalarValue(nameof(Application_events_retain_templates_event_ids_and_operation_context_through_the_safe_sink)));
        entry.Properties["OperationId"].Should().BeOfType<ScalarValue>().Which.Value.Should().BeOfType<string>().Which.Should().HaveLength(32);
        entry.Exception!.ToString().Should().NotContain(failure.Message);
    }

    [Fact]
    public void Unrecognized_templates_cannot_bypass_redaction_using_an_existing_event_id_or_property_name()
    {
        var fixture = new GamebookFixture();
        var secret = fixture.Data.Lorem.Paragraph();
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        using var logger = new LoggerConfiguration().WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();
        using var factory = LoggerFactory.Create(builder => builder.AddSerilog(logger, dispose: false));
        var adapter = factory.CreateLogger<UiOperationRunner>();
        var knownEvent = new EventId(2004);

        adapter.LogWarning(knownEvent, secret);
        adapter.LogWarning(knownEvent, "Unreviewed operation {OperationName}", secret);

        sink.Events.Should().HaveCount(2);
        sink.Events.Should().OnlyContain(entry => !entry.RenderMessage().Contains(secret, StringComparison.Ordinal));
        sink.Events.SelectMany(entry => entry.Properties.Values).Select(value => value.ToString()).Should().NotContain(value => value.Contains(secret, StringComparison.Ordinal));
    }

    [Fact]
    public void All_declared_application_events_retain_their_reviewed_templates()
    {
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        using var logger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();
        var assemblies = new[]
        {
            typeof(UiOperationRunner).Assembly,
            typeof(Gamebook.Editor.ViewModels.EntryEditorViewModel).Assembly,
            typeof(Gamebook.Desktop.ViewModels.MainWindowViewModel).Assembly,
            typeof(ApplicationLogHost).Assembly,
        };
        var events = assemblies.SelectMany(assembly => assembly.GetTypes()).SelectMany(type =>
            type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance)
                .SelectMany(method => method.GetCustomAttributes<LoggerMessageAttribute>().Select(definition => (Type: type, Definition: definition)))).ToArray();
        events.Should().NotBeEmpty();

        foreach (var applicationEvent in events)
        {
            logger.ForContext("SourceContext", applicationEvent.Type.FullName)
                .ForContext("EventId", new { Id = applicationEvent.Definition.EventId }, destructureObjects: true)
                .Write(LogEventLevel.Information, applicationEvent.Definition.Message!);
        }

        sink.Events.Select(entry => entry.MessageTemplate.Text).Should().Equal(events.Select(applicationEvent => applicationEvent.Definition.Message));
    }

    [Fact]
    public void Matching_a_process_template_alone_does_not_expose_unreviewed_metadata()
    {
        var privateValue = new GamebookFixture().Data.Random.Hash();
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        using var logger = new LoggerConfiguration().WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();

        logger.ForContext("OperationName", privateValue).Information("Application starting");

        var entry = sink.Events.Should().ContainSingle().Which;
        entry.RenderMessage().Should().Be("External diagnostic event");
        entry.Properties["OperationName"].ToString().Should().NotContain(privateValue);
    }

    [Fact]
    public void Malformed_feature_setting_reaches_the_sink_with_its_registered_name_and_no_raw_value()
    {
        const string name = "EXAMPLE";
        var privateValue = new GamebookFixture().Data.Random.Hash();
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
        using var logger = new LoggerConfiguration().WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();
        using var factory = LoggerFactory.Create(builder => builder.AddSerilog(logger, dispose: false));

        _ = new EnvironmentFeatureDefinitionProvider([new(name)], _ => privateValue, factory.CreateLogger<EnvironmentFeatureDefinitionProvider>());

        var entry = sink.Events.Should().ContainSingle().Which;
        entry.Level.Should().Be(LogEventLevel.Warning);
        entry.RenderMessage().Should().Contain(name).And.NotContain(privateValue);
        entry.Properties["FlagName"].Should().Be(new ScalarValue(name));
        entry.Properties.Values.Select(value => value.ToString()).Should().NotContain(value => value.Contains(privateValue, StringComparison.Ordinal));
    }

    private static Exception CaptureFailure(string message)
    {
        try
        {
            throw new InvalidOperationException(message, new ArgumentException(message));
        }
        catch (InvalidOperationException exception)
        {
            return exception;
        }
    }

    private sealed class RecordingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
