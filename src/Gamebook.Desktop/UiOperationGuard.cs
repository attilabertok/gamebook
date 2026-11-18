using Gamebook.UI.Operations;

namespace Gamebook.Desktop;

public sealed class UiOperationGuard(IErrorDialogService errorDialogService)
{
    private readonly UiOperationRunner runner =
        new((errorDialogService ?? throw new ArgumentNullException(nameof(errorDialogService))).ShowErrorAsync);

    public Task<UiOperationOutcome> RunWithOutcomeAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        CancellationToken cancellationToken = default) =>
        runner.RunAsync(operation, onFailure, cancellationToken);

    public async Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        CancellationToken cancellationToken = default) =>
        await runner.RunAsync(operation, onFailure, cancellationToken) == UiOperationOutcome.Completed;
}
