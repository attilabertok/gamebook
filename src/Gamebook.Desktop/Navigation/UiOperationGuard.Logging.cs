using System.Runtime.CompilerServices;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Navigation;

public sealed partial class UiOperationGuard
{
    public partial Task<UiOperationOutcome> RunWithOutcomeAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        [CallerMemberName] string operationName = "",
        CancellationToken cancellationToken = default);

    public partial Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        [CallerMemberName] string operationName = "",
        CancellationToken cancellationToken = default);
}
