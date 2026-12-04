using Avalonia.Controls;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.Preview;
using Gamebook.Editor.TargetSelection;
using Gamebook.Editor.Validation;

namespace Gamebook.Editor.Dialogs;

public interface IDialogService
{
    async Task<Domain.Foundation.Option<EditorNavigationIntentBase>> ShowPreviewNavigationAsync(Window? owner, EntryPreview preview, CancellationToken cancellationToken = default)
    {
        var target = await ShowPreviewAsync(owner, preview, cancellationToken);
        return target is { } id
            ? Domain.Foundation.Option<EditorNavigationIntentBase>.Some(new EditorNavigationIntentBase.EditEntry(id))
            : Domain.Foundation.Option<EditorNavigationIntentBase>.None();
    }

    async Task<Domain.Foundation.Option<EditorNavigationIntentBase>> ShowPlaytestNavigationAsync(Window? owner, PlaytestViewModel playtest, CancellationToken cancellationToken = default)
    {
        var target = await ShowPlaytestAsync(owner, playtest, cancellationToken);
        return target is { } id
            ? Domain.Foundation.Option<EditorNavigationIntentBase>.Some(new EditorNavigationIntentBase.EditEntry(id))
            : Domain.Foundation.Option<EditorNavigationIntentBase>.None();
    }

    Task<EntryId?> ShowPlaytestAsync(Window? owner, PlaytestViewModel playtest, CancellationToken cancellationToken = default) =>
        Task.FromResult<EntryId?>(null);

    Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, string entryDescription, CancellationToken cancellationToken = default) =>
        Task.FromResult(UnsavedChangesDecision.Cancel);

    Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) => Task.FromResult(false);

    Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken cancellationToken = default) =>
        Task.FromResult(UnsavedChangesDecision.Cancel);

    Task<TargetPickerDialogResult?> SelectTargetAsync(Window? owner, TargetPickerViewModel picker, CancellationToken cancellationToken = default) =>
        Task.FromResult<TargetPickerDialogResult?>(null);

    Task<SavedContentDecision> ConfirmValidationScopeAsync(Window? owner, CancellationToken cancellationToken = default) =>
        Task.FromResult(SavedContentDecision.Cancel);

    Task<SavedContentDecision> ConfirmPlaytestScopeAsync(Window? owner, CancellationToken cancellationToken = default) =>
        Task.FromResult(SavedContentDecision.Cancel);

    Task ShowErrorAsync(string message, CancellationToken cancellationToken = default);

    void ShowProseHelp(Window owner)
    {
    }

    Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    Task<bool> ConfirmRenameCharacterAsync(CharacterName from, CharacterName to, int lineCount, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    Task<bool> ConfirmRenameCharacterAsync(CharacterReferenceRename rename, CharacterUsageCounts usage, CancellationToken cancellationToken = default) =>
        ConfirmRenameCharacterAsync(rename.From, rename.To, usage.Total, cancellationToken);

    Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, int lineCount, CancellationToken cancellationToken = default) =>
        Task.FromResult(false);

    Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, CharacterUsageCounts usage, CancellationToken cancellationToken = default) =>
        ConfirmDeleteCharacterAsync(name, usage.Total, cancellationToken);

    Task<EntryId?> ShowInboundReferencesAsync(
        Window? owner,
        EntryHasInboundReferences blocked,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> ShowPreviewAsync(Window? owner, EntryPreview preview, CancellationToken cancellationToken = default) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> SelectValidationStartEntryAsync(
        Window? owner,
        TargetPickerViewModel picker,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> ShowValidationResultsAsync(
        Window? owner,
        ValidationResultsViewModel results,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<EntryId?>(null);
}
