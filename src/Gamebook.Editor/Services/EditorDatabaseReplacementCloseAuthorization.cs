using Avalonia.Controls;

namespace Gamebook.Editor.Services;

internal sealed class EditorDatabaseReplacementCloseAuthorization(
    EditorNavigationService navigationService,
    Func<CancellationToken, Task<bool>> saveAsync)
{
    private readonly EditorNavigationService _navigationService =
        navigationService ?? throw new ArgumentNullException(nameof(navigationService));
    private readonly Func<CancellationToken, Task<bool>> _saveAsync =
        saveAsync ?? throw new ArgumentNullException(nameof(saveAsync));

    public bool IsAuthorized { get; private set; }

    public async Task<bool> AuthorizeAsync(Window? owner, CancellationToken ct)
    {
        IsAuthorized = await _navigationService.CanCloseAsync(_saveAsync, owner, ct);
        return IsAuthorized;
    }

    public void Revoke() => IsAuthorized = false;
}
