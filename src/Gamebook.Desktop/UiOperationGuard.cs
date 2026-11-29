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
        string operationName,
        CancellationToken cancellationToken) =>
        runner.RunAsync(operation, onFailure, operationName, cancellationToken);

    public async partial Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure,
        string operationName,
        CancellationToken cancellationToken) =>
        await runner.RunAsync(operation, onFailure, operationName, cancellationToken) == UiOperationOutcome.Completed;
}
