using System.Runtime.CompilerServices;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop;

public sealed partial class UiOperationGuard
{
    public partial Task<UiOperationOutcome> RunWithOutcomeAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        CancellationToken cancellationToken = default,
        [CallerMemberName] string operationName = "");

    public partial Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        CancellationToken cancellationToken = default,
        [CallerMemberName] string operationName = "");
}
