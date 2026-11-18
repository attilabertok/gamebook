using AutoFixture;
using FluentAssertions;
using GameBook.Testing.Common;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Logging;

public sealed class OperationLoggingTests
{
    [Fact]
    public async Task Handled_failure_keeps_the_exception_and_structured_operation_context()
    {
        var fixture = new GamebookFixture();
        var logger = new RecordingLogger<UiOperationRunner>();
        fixture.Inject<ILogger<UiOperationRunner>>(logger);
        fixture.Inject<Func<string, CancellationToken, Task>>((_, _) => Task.CompletedTask);
        var runner = fixture.Create<UiOperationRunner>();
        var failure = new InvalidOperationException(fixture.Data.Lorem.Sentence());

        var outcome = await runner.RunAsync(_ => throw failure, null, TestContext.Current.CancellationToken);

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

        var outcome = await runner.RunAsync(_ => Task.CompletedTask, null, TestContext.Current.CancellationToken);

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

        var outcome = await runner.RunAsync(token => Task.FromCanceled(token), null, cancellation.Token);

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
        var outcome = await runner.RunAsync(_ => throw described, null, TestContext.Current.CancellationToken);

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

        await runner.RunAsync(_ => Task.CompletedTask, null, TestContext.Current.CancellationToken);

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
            null,
            cancellation.Token);

        outcome.Should().Be(UiOperationOutcome.Cancelled);
        logger.Events.Should().ContainSingle(entry => entry.Level == LogLevel.Error).Which.Exception.Should().BeSameAs(exception);
    }
}
