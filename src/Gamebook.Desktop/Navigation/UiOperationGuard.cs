using Gamebook.Desktop.Dialogs;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Navigation;

public sealed partial class UiOperationGuard(IErrorDialogService errorDialogService, ILoggerFactory? loggerFactory = null)
{
    private readonly UiOperationRunner runner =
        UiOperationRunner.Create((errorDialogService ?? throw new ArgumentNullException(nameof(errorDialogService))).ShowErrorAsync, loggerFactory);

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
