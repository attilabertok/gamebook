using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop;

public sealed partial class UiOperationGuard(IErrorDialogService errorDialogService, ILogger<UiOperationRunner>? logger = null)
{
    private readonly UiOperationRunner runner =
        new((errorDialogService ?? throw new ArgumentNullException(nameof(errorDialogService))).ShowErrorAsync, logger);

    public partial Task<UiOperationOutcome> RunWithOutcomeAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure,
        CancellationToken cancellationToken,
        string operationName) =>
        runner.RunAsync(operation, onFailure, cancellationToken, operationName);

    public async partial Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure,
        CancellationToken cancellationToken,
        string operationName) =>
        await runner.RunAsync(operation, onFailure, cancellationToken, operationName) == UiOperationOutcome.Completed;
}
