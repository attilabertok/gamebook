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
        CancellationToken cancellationToken,
        string operationName) =>
        await runner.RunAsync(operation, null, cancellationToken, operationName) == UiOperationOutcome.Completed;
}
