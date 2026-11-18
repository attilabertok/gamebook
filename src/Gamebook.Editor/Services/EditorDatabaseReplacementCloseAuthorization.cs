using Avalonia.Controls;

namespace Gamebook.Editor.Services;

internal sealed class EditorDatabaseReplacementCloseAuthorization(
    EditorNavigationService navigationService,
    Func<CancellationToken, Task<bool>> saveAsync)
{
    private readonly EditorNavigationService navigationService =
        navigationService ?? throw new ArgumentNullException(nameof(navigationService));

    private readonly Func<CancellationToken, Task<bool>> saveAsync =
        saveAsync ?? throw new ArgumentNullException(nameof(saveAsync));

    public bool IsAuthorized { get; private set; }

    public async Task<bool> AuthorizeAsync(Window? owner, CancellationToken ct)
    {
        IsAuthorized = await navigationService.CanCloseAsync(saveAsync, owner, ct);
        return IsAuthorized;
    }

    public void Revoke() => IsAuthorized = false;
}
