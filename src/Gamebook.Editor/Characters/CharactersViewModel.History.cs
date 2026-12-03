using Avalonia.Controls;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Navigation;

namespace Gamebook.Editor.Characters;

public sealed partial class CharactersViewModel
{
    private EditorHistory<CharacterName> history = EditorHistory<CharacterName>.Empty;
    private bool changingSelection;

    public bool CanGoBack => CanChangeSelection && history.CanGoBack;

    public bool CanGoForward => CanChangeSelection && history.CanGoForward;

    private bool CanChangeSelection => !IsBusy && !changingSelection;

    public Task<bool> GoBackAsync(Window? owner, CancellationToken cancellationToken = default) =>
        CanGoBack ? VisitHistoryAsync(history.Position - 1, owner, cancellationToken) : Task.FromResult(false);

    public Task<bool> GoForwardAsync(Window? owner, CancellationToken cancellationToken = default) =>
        CanGoForward ? VisitHistoryAsync(history.Position + 1, owner, cancellationToken) : Task.FromResult(false);

    private Task<bool> VisitHistoryAsync(int position, Window? owner, CancellationToken cancellationToken = default)
    {
        var target = Items.FirstOrDefault(item => item.Name.Equals(history.Entries[position]));
        return target is null ? Task.FromResult(false) : ChangeSelectionAsync(target, history.At(position), owner, cancellationToken);
    }

    private async Task<bool> ChangeSelectionAsync(CharacterItemViewModel item, EditorHistory<CharacterName> next, Window? owner, CancellationToken cancellationToken = default)
    {
        if (!CanChangeSelection)
        {
            return false;
        }

        changingSelection = true;
        NotifyHistory();
        try
        {
            if (!await EnsurePendingColourAsync(owner, cancellationToken))
            {
                return false;
            }

            cancellationToken.ThrowIfCancellationRequested();
            history = next;
            Selected = item;
            if (!FilteredItems.Contains(item))
            {
                SearchText = string.Empty;
            }

            return true;
        }
        finally
        {
            changingSelection = false;
            NotifyHistory();
        }
    }

    private void NotifyHistory()
    {
        OnPropertyChanged(nameof(CanGoBack));
        OnPropertyChanged(nameof(CanGoForward));
    }
}
