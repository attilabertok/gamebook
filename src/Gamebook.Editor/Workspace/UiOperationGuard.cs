using Gamebook.Editor.Dialogs;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Editor.Workspace;

public sealed partial class UiOperationGuard(IDialogService dialogService, ILoggerFactory? loggerFactory = null)
{
    private readonly UiOperationRunner runner =
        UiOperationRunner.Create((dialogService ?? throw new ArgumentNullException(nameof(dialogService))).ShowErrorAsync, loggerFactory);

    public async partial Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        string operationName,
        CancellationToken cancellationToken) =>
        await runner.RunAsync(operation, operationName: operationName, cancellationToken: cancellationToken) == UiOperationOutcome.Completed;
}
