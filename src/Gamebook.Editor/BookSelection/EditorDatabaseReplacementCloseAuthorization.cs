using Gamebook.Editor.Drafts;
using Gamebook.Editor.Navigation;

namespace Gamebook.Editor.BookSelection;

internal sealed class EditorDatabaseReplacementCloseAuthorization(
    EditorNavigationService navigationService,
    EditorDraftContext context)
{
    private readonly EditorNavigationService navigationService =
        navigationService ?? throw new ArgumentNullException(nameof(navigationService));

    private readonly EditorDraftContext context =
        context ?? throw new ArgumentNullException(nameof(context));

    public bool IsAuthorized { get; private set; }

    public async Task<bool> AuthorizeAsync(CancellationToken cancellationToken = default)
    {
        IsAuthorized = await navigationService.CanCloseAsync(context, cancellationToken);
        return IsAuthorized;
    }

    public void Revoke() => IsAuthorized = false;
}
