using Avalonia.Controls;
using Gamebook.Domain;
using Gamebook.Editor.Services;

namespace Gamebook.Editor.ViewModels;

public sealed partial class CharactersViewModel
{
    private EditorHistory<CharacterName> history = EditorHistory<CharacterName>.Empty;
    private bool changingSelection;

    public bool CanGoBack => CanChangeSelection && history.CanGoBack;

    public bool CanGoForward => CanChangeSelection && history.CanGoForward;

    private bool CanChangeSelection => !IsBusy && !changingSelection;

    public Task<bool> GoBackAsync(Window? owner, CancellationToken ct) =>
        CanGoBack ? VisitHistoryAsync(history.Position - 1, owner, ct) : Task.FromResult(false);

    public Task<bool> GoForwardAsync(Window? owner, CancellationToken ct) =>
        CanGoForward ? VisitHistoryAsync(history.Position + 1, owner, ct) : Task.FromResult(false);

    private Task<bool> VisitHistoryAsync(int position, Window? owner, CancellationToken ct)
    {
        var target = Items.FirstOrDefault(item => item.Name.Equals(history.Entries[position]));
        return target is null ? Task.FromResult(false) : ChangeSelectionAsync(target, history.At(position), owner, ct);
    }

    private async Task<bool> ChangeSelectionAsync(CharacterItemViewModel item, EditorHistory<CharacterName> next, Window? owner, CancellationToken ct)
    {
        if (!CanChangeSelection)
        {
            return false;
        }

        changingSelection = true;
        NotifyHistory();
        try
        {
            if (!await EnsurePendingColourAsync(owner, ct))
            {
                return false;
            }

            ct.ThrowIfCancellationRequested();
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
