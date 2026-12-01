using AutoFixture;
using FluentAssertions;
using GameBook.Testing.Common;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Tests;

[Trait("Category", "Component")]
public sealed class UiOperationRunnerTests
{
    [Fact]
    public async Task Omitted_operation_options_run_the_callback_with_the_default_token()
    {
        var runner = CreateRunner((_, _) => throw new InvalidOperationException());
        CancellationToken? received = null;

        // Omitting the token is the contract under test.
#pragma warning disable xUnit1051
        var outcome = await runner.RunAsync(token =>
        {
            received = token;
            return Task.CompletedTask;
        });
#pragma warning restore xUnit1051

        outcome.Should().Be(UiOperationOutcome.Completed);
        received.Should().Be(CancellationToken.None);
    }

    [Fact]
    public async Task Failure_is_presented_before_the_app_specific_failure_hook()
    {
        var fixture = new GamebookFixture();
        var message = fixture.Create<string>();
        var presented = new List<string>();
        var order = new List<UiOperationOutcome>();
        var runner = CreateRunner((error, _) =>
        {
            presented.Add(error);
            order.Add(UiOperationOutcome.Failed);
            return Task.CompletedTask;
        });
        var outcome = await runner.RunAsync(
            _ => throw new InvalidOperationException(message),
            _ =>
            {
                order.Should().Equal(UiOperationOutcome.Failed);
                return Task.CompletedTask;
            },
            cancellationToken: TestContext.Current.CancellationToken);
        outcome.Should().Be(UiOperationOutcome.Failed);
        presented.Should().Equal(message);
    }

    [Fact]
    public async Task Successful_operation_does_not_present_an_error()
    {
        var runner = CreateRunner((_, _) => throw new InvalidOperationException());
        (await runner.RunAsync(_ => Task.CompletedTask, cancellationToken: TestContext.Current.CancellationToken))
            .Should().Be(UiOperationOutcome.Completed);
    }

    [Fact]
    public async Task Token_cancellation_skips_error_presentation_and_failure_hook()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var runner = CreateRunner((_, _) => throw new InvalidOperationException());
        var outcome = await runner.RunAsync(
            token => Task.FromCanceled(token),
            _ => throw new InvalidOperationException(),
            cancellationToken: cancellation.Token);
        outcome.Should().Be(UiOperationOutcome.Cancelled);
    }

    [Fact]
    public async Task Presenter_fault_propagates_without_running_the_failure_hook()
    {
        var fixture = new GamebookFixture();
        var failure = new InvalidOperationException(fixture.Create<string>());
        var runner = CreateRunner((_, _) => throw failure);
        var operation = () => runner.RunAsync(
            _ => throw new InvalidOperationException(fixture.Create<string>()),
            _ => throw new NotSupportedException(),
            cancellationToken: TestContext.Current.CancellationToken);
        (await operation.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
    }

    [Fact]
    public async Task Failure_hook_fault_propagates()
    {
        var fixture = new GamebookFixture();
        var failure = new InvalidOperationException(fixture.Create<string>());
        var runner = CreateRunner((_, _) => Task.CompletedTask);
        var operation = () => runner.RunAsync(
            _ => throw new InvalidOperationException(fixture.Create<string>()),
            _ => throw failure,
            cancellationToken: TestContext.Current.CancellationToken);
        (await operation.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(failure);
    }

    private static UiOperationRunner CreateRunner(Func<string, CancellationToken, Task> presentErrorAsync)
    {
        var fixture = new GamebookFixture();
        fixture.Inject(presentErrorAsync);
        return fixture.Create<UiOperationRunner>();
    }
}
