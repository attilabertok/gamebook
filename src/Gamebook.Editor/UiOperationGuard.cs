using Gamebook.Editor.Services;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;

namespace Gamebook.Editor;

public sealed partial class UiOperationGuard(IDialogService dialogService, ILogger<UiOperationRunner>? logger = null)
{
    private readonly UiOperationRunner runner =
        new((dialogService ?? throw new ArgumentNullException(nameof(dialogService))).ShowErrorAsync, logger);

    public async partial Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        string operationName,
        CancellationToken cancellationToken) =>
        await runner.RunAsync(operation, operationName: operationName, cancellationToken: cancellationToken) == UiOperationOutcome.Completed;
}
