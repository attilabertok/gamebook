using System.Diagnostics;
using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Testing.Common.Dialogs;
using Gamebook.Desktop.Testing.Common.Editor.Dialogs;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Testing.Common;
using Gamebook.UI.Operations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Tests.Component.Logging;

public sealed class OperationLoggingTests
{
    [Fact]
    public async Task Both_window_guards_record_the_calling_member_and_forward_its_token()
    {
        var logger = new RecordingLogger<UiOperationRunner>();
        using var factory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(new RunnerLogProvider(logger)));
        using var services = new ServiceCollection().AddSingleton<ILoggerFactory>(factory).BuildServiceProvider();
        var reader = ActivatorUtilities.CreateInstance<UiOperationGuard>(services, new FakeErrorDialogService([]));
        var editor = ActivatorUtilities.CreateInstance<Gamebook.Editor.Workspace.UiOperationGuard>(services, new RecordingDialogService());
        var token = TestContext.Current.CancellationToken;
        var received = new List<CancellationToken>();

        await reader.RunWithOutcomeAsync(Observe, cancellationToken: token);
        await reader.RunAsync(Observe, cancellationToken: token);
        await editor.RunAsync(Observe, cancellationToken: token);

        received.Should().Equal(token, token, token);
        logger.Events.Select(entry => entry.Properties["OperationName"]).Should().Equal(Enumerable.Repeat(nameof(Both_window_guards_record_the_calling_member_and_forward_its_token), received.Count));

        Task Observe(CancellationToken supplied)
        {
            received.Add(supplied);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Cancelling_book_selection_correlates_the_reader_outcome_with_its_completed_callback()
    {
        using var fixture = new ReaderFixture();
        var runnerLog = new RecordingLogger<UiOperationRunner>();
        var actionLog = new RecordingLogger<ReaderActions>();
        using var factory = LoggerFactory.Create(builder => builder.SetMinimumLevel(LogLevel.Debug).AddProvider(new RunnerLogProvider(runnerLog)));
        fixture.Inject<ILoggerFactory>(factory);
        fixture.Inject<ILogger<ReaderActions>>(actionLog);
        using var actions = fixture.Create<ReaderActions>();
        using var parent = new Activity("Caller").SetIdFormat(ActivityIdFormat.W3C).Start();

        var outcome = await actions.OpenBookAsync();

        outcome.Should().Be(UiOperationOutcome.Cancelled);
        var callback = runnerLog.Events.Should().ContainSingle(entry => entry.EventId.Id == 2001).Which;
        var cancelled = actionLog.Events.Should().ContainSingle(entry => entry.EventId.Id == 3011).Which;
        callback.Context["OperationId"].Should().Be(parent.TraceId.ToString());
        cancelled.Context["OperationId"].Should().Be(callback.Context["OperationId"]);
        cancelled.Context["ReaderAction"].Should().Be(ReaderActionKind.OpenBook);
        Activity.Current.Should().BeSameAs(parent);
    }

    [Fact]
    public async Task Handled_failure_keeps_the_exception_and_structured_operation_context()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<UiOperationRunner>();
        fixture.Inject<ILogger<UiOperationRunner>>(logger);
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => Task.CompletedTask);
        var runner = fixture.Create<UiOperationRunner>();
        var failure = new InvalidOperationException(fixture.Data.Lorem.Sentence());

        var outcome = await runner.RunAsync(_ => throw failure, cancellationToken: TestContext.Current.CancellationToken);

        outcome.Should().Be(UiOperationOutcome.Failed);
        var entry = logger.Events.Should().ContainSingle(log => log.Level == LogLevel.Error).Which;
        entry.Exception.Should().BeSameAs(failure);
        entry.Message.Should().NotContain(failure.Message);
        entry.Context.Keys.Should().Contain("OperationId");
        entry.Properties.Keys.Should().Contain("OperationName");
    }

    [Fact]
    public async Task Successful_operation_is_correlated_and_does_not_leak_scope_into_the_caller()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<UiOperationRunner>();
        fixture.Inject<ILogger<UiOperationRunner>>(logger);
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => Task.CompletedTask);
        var runner = fixture.Create<UiOperationRunner>();

        var outcome = await runner.RunAsync(_ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken);

        outcome.Should().Be(UiOperationOutcome.Completed);
        logger.Events.Should().ContainSingle(log => log.Level == LogLevel.Debug)
            .Which.Context.Keys.Should().Contain("OperationId");
        logger.LogInformation("Scope probe");
        logger.Events.Last().Context.Should().BeEmpty();
    }

    [Fact]
    public async Task Cancellation_has_no_error_or_warning_event()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<UiOperationRunner>();
        fixture.Inject<ILogger<UiOperationRunner>>(logger);
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => Task.CompletedTask);
        var runner = fixture.Create<UiOperationRunner>();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var outcome = await runner.RunAsync(token => Task.FromCanceled(token), cancellationToken: cancellation.Token);

        outcome.Should().Be(UiOperationOutcome.Cancelled);
        logger.Events.Should().NotContain(log => log.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Expected_failure_is_a_rejection_and_retains_the_original_exception()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<UiOperationRunner>();
        fixture.Inject<ILogger<UiOperationRunner>>(logger);
        var presentedMessage = string.Empty;
        fixture.Inject<Func<string, CancellationToken, Task>>((message, _) =>
        {
            presentedMessage = message;
            return Task.CompletedTask;
        });
        var runner = fixture.Create<UiOperationRunner>();
        var failure = new InvalidOperationException(fixture.Data.Lorem.Sentence());
        var kind = fixture.Create<string>();

        var described = OperationFailureLogging.MarkExpected(failure, kind);
        var outcome = await runner.RunAsync(_ => throw described, cancellationToken: TestContext.Current.CancellationToken);

        described.Should().BeSameAs(failure);
        outcome.Should().Be(UiOperationOutcome.Failed);
        presentedMessage.Should().Be(failure.Message);
        logger.Events.Should().ContainSingle(entry => entry.Level == LogLevel.Warning).Which.Properties["FailureKind"].Should().Be(kind);
        logger.Events.Should().NotContain(entry => entry.Level == LogLevel.Error);
    }

    [Fact]
    public async Task Returning_from_a_callback_does_not_claim_business_success()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<UiOperationRunner>();
        fixture.Inject<ILogger<UiOperationRunner>>(logger);
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => Task.CompletedTask);
        var runner = fixture.Create<UiOperationRunner>();

        await runner.RunAsync(_ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken);

        logger.Events.Should().NotContain(entry => entry.Level == LogLevel.Information);
    }

    [Fact]
    public async Task Unexpected_failure_during_cancellation_is_logged_without_presenting_an_error()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<UiOperationRunner>();
        fixture.Inject<ILogger<UiOperationRunner>>(logger);
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => throw new InvalidOperationException());
        var runner = fixture.Create<UiOperationRunner>();
        var exception = new IOException(fixture.Data.Lorem.Sentence());
        using var cancellation = new CancellationTokenSource();

        var outcome = await runner.RunAsync(
            _ =>
            {
                cancellation.Cancel();
                throw exception;
            },
            cancellationToken: cancellation.Token);

        outcome.Should().Be(UiOperationOutcome.Cancelled);
        logger.Events.Should().ContainSingle(entry => entry.Level == LogLevel.Error).Which.Exception.Should().BeSameAs(exception);
    }

    private sealed class RunnerLogProvider(RecordingLogger<UiOperationRunner> logger) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) =>
            categoryName == typeof(UiOperationRunner).FullName ? logger : NullLogger.Instance;

        public void Dispose()
        {
        }
    }
}
