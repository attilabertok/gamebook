using System.Collections.Immutable;
using Avalonia.Controls;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;

namespace Gamebook.Editor.Services;

public interface IDialogService
{
    async Task<Gamebook.Domain.Foundation.Option<EditorNavigationIntent>> ShowPreviewNavigationAsync(Window? owner, EntryPreview preview, CancellationToken ct)
    {
        var target = await ShowPreviewAsync(owner, preview, ct);
        return target is { } id
            ? Gamebook.Domain.Foundation.Option<EditorNavigationIntent>.Some(new EditorNavigationIntent.EditEntry(id))
            : Gamebook.Domain.Foundation.Option<EditorNavigationIntent>.None();
    }

    async Task<Gamebook.Domain.Foundation.Option<EditorNavigationIntent>> ShowPlaytestNavigationAsync(Window? owner, PlaytestViewModel playtest, CancellationToken ct)
    {
        var target = await ShowPlaytestAsync(owner, playtest, ct);
        return target is { } id
            ? Gamebook.Domain.Foundation.Option<EditorNavigationIntent>.Some(new EditorNavigationIntent.EditEntry(id))
            : Gamebook.Domain.Foundation.Option<EditorNavigationIntent>.None();
    }

    Task<EntryId?> ShowPlaytestAsync(Window? owner, PlaytestViewModel playtest, CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);

    Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, string entryDescription, CancellationToken ct) =>
        Task.FromResult(UnsavedChangesDecision.Cancel);

    Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken ct) => Task.FromResult(false);

    Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken ct) =>
        Task.FromResult(UnsavedChangesDecision.Cancel);

    Task<TargetPickerDialogResult?> SelectTargetAsync(Window? owner, TargetPickerViewModel picker, CancellationToken ct) =>
        Task.FromResult<TargetPickerDialogResult?>(null);

    Task<SavedContentDecision> ConfirmValidationScopeAsync(Window? owner, CancellationToken ct) =>
        Task.FromResult(SavedContentDecision.Cancel);

    Task<SavedContentDecision> ConfirmPlaytestScopeAsync(Window? owner, CancellationToken ct) =>
        Task.FromResult(SavedContentDecision.Cancel);

    Task ShowErrorAsync(string message, CancellationToken ct);

    void ShowProseHelp(Window owner)
    {
    }

    Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken ct) =>
        Task.FromResult(false);

    Task<bool> ConfirmRenameCharacterAsync(CharacterName from, CharacterName to, int lineCount, CancellationToken ct) =>
        Task.FromResult(false);

    Task<bool> ConfirmRenameCharacterAsync(CharacterName from, CharacterName to, CharacterUsageCounts usage, CancellationToken ct) =>
        ConfirmRenameCharacterAsync(from, to, usage.Total, ct);

    Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, int lineCount, CancellationToken ct) =>
        Task.FromResult(false);

    Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, CharacterUsageCounts usage, CancellationToken ct) =>
        ConfirmDeleteCharacterAsync(name, usage.Total, ct);

    Task<EntryId?> ShowInboundReferencesAsync(
        Window? owner,
        EntryId targetEntryId,
        ImmutableArray<EntryReference> references,
        CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> ShowPreviewAsync(Window? owner, EntryPreview preview, CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> SelectValidationStartEntryAsync(
        Window? owner,
        TargetPickerViewModel picker,
        CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> ShowValidationResultsAsync(
        Window? owner,
        ValidationResultsViewModel results,
        CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);
}
