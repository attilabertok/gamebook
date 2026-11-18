using Gamebook.Editor.Services;
using Gamebook.UI.Operations;

namespace Gamebook.Editor;

public sealed class UiOperationGuard(IDialogService dialogService)
{
    private readonly UiOperationRunner runner =
        new((dialogService ?? throw new ArgumentNullException(nameof(dialogService))).ShowErrorAsync);

    public async Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken) =>
        await runner.RunAsync(operation, null, cancellationToken) == UiOperationOutcome.Completed;
}
