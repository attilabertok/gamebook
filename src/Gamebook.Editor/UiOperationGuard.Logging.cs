using System.Runtime.CompilerServices;

namespace Gamebook.Editor;

public sealed partial class UiOperationGuard
{
    public partial Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        CancellationToken cancellationToken,
        [CallerMemberName] string operationName = "");
}
