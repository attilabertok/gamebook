using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using AutoFixture;
using FluentAssertions;
using GameBook.Common.Logging;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.Logging;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Tests.Component.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace Gamebook.Infrastructure.Tests.Component.Logging;

public sealed class ApplicationLogHostTests
{
    private readonly Fixture fixture = new();

    [Fact]
    public void Book_providers_share_the_process_log_and_shutdown_flushes_it_once()
    {
        var sink = new RecordingSink();
        var target = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(sink).CreateLogger();
        var provider = ApplicationLogPolicy.Configure(new(), ApplicationKind.Reader, fixture.Create<string>(), fixture.Create<Guid>(), LogEventLevel.Verbose)
            .WriteTo.Sink(new SafeDiagnosticSink(target)).CreateLogger();
        var database = Path.Combine(Path.GetTempPath(), fixture.Create<string>() + ".db");

        ApplicationLogHost.Run(ApplicationKind.Reader, provider, host =>
        {
            var services = new ServiceCollection();
            host.RegisterBookLogging(services, database);
            using (var book = services.BuildServiceProvider())
            {
                book.GetRequiredService<ILogger<ApplicationLogHostTests>>().LogTrace("Book diagnostic");
            }

            sink.DisposeCount.Should().Be(0);
        });

        sink.DisposeCount.Should().Be(1);
        sink.Events.Select(entry => entry.MessageTemplate.Text).Should().Equal("Application starting", "External diagnostic event", "Application shutting down");
        sink.Events.Select(entry => entry.Properties["SessionId"]).Distinct().Should().ContainSingle();
        var bookEvent = sink.Events[1];
        bookEvent.Level.Should().Be(LogEventLevel.Verbose);
        bookEvent.Properties["BookId"].Should().Be(new ScalarValue(LogIdentifier.Fingerprint(database)));
        foreach (var entry in new[] { sink.Events[0], sink.Events[2] })
        {
            entry.Properties["SourceContext"].Should().Be(new ScalarValue(typeof(ApplicationLogHost).FullName));
            entry.Properties.Should().NotContainKey("BookId");
        }
    }

    [Fact]
    public void Fatal_run_attaches_and_rethrows_the_original_exception_after_flushing()
    {
        var failure = new InvalidOperationException(fixture.Create<string>());
        var sink = new RecordingSink();
        var provider = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();

        var run = () => ApplicationLogHost.Run(ApplicationKind.Editor, provider, _ => throw failure);

        run.Should().ThrowExactly<InvalidOperationException>().Which.Should().BeSameAs(failure);
        sink.DisposeCount.Should().Be(1);
        sink.Events.Select(entry => entry.MessageTemplate.Text).Should().Equal("Application starting", "Application terminated unexpectedly");
        var fatal = sink.Events[1];
        fatal.Level.Should().Be(LogEventLevel.Fatal);
        fatal.Exception.Should().BeSameAs(failure);
        fatal.Properties["SourceContext"].Should().Be(new ScalarValue(typeof(ApplicationLogHost).FullName));
        fatal.Properties["EventId"].Should().BeOfType<StructureValue>().Which.Properties.Should()
            .Contain(property => property.Name == "Id" && property.Value.Equals(new ScalarValue(1022)));
    }

    [Fact]
    [SuppressMessage("Usage", "xUnit1051", Justification = "Exercises both the synchronous and cancellable migration entry points.")]
    public async Task Book_migrations_share_the_callers_trace_and_release_their_logging_scope()
    {
        using var database = new SqliteTestDatabase(nameof(Book_migrations_share_the_callers_trace_and_release_their_logging_scope));
        using var activity = new Activity(nameof(DatabaseInitializer)).SetIdFormat(ActivityIdFormat.W3C).Start();
        var sink = new RecordingSink();
        var provider = new LoggerConfiguration().Enrich.FromLogContext().WriteTo.Sink(sink).CreateLogger();
        using var factory = new Serilog.Extensions.Logging.SerilogLoggerFactory(provider, dispose: true);
        var logger = factory.CreateLogger<DatabaseInitializer>();
        var initializer = new DatabaseInitializer(database.CreateFactory(), logger);

        initializer.Initialize();
        await initializer.Initialize(TestContext.Current.CancellationToken);
        logger.LogInformation("After migration");

        sink.Events.Select(entry => entry.MessageTemplate.Text).Should().Equal(
            "Database migration started",
            "Database migration completed in {ElapsedMilliseconds} ms",
            "Database migration started",
            "Database migration completed in {ElapsedMilliseconds} ms",
            "After migration");
        var migrations = sink.Events.Take(sink.Events.Count - 1);
        migrations.Should().OnlyContain(entry => entry.Properties["OperationId"].Equals(new ScalarValue(activity.TraceId.ToString())));
        sink.Events.Last().Properties.Should().NotContainKey("OperationId");
    }

    private sealed class RecordingSink : ILogEventSink, IDisposable
    {
        public List<LogEvent> Events { get; } = [];

        public int DisposeCount { get; private set; }

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);

        public void Dispose() => DisposeCount++;
    }
}
