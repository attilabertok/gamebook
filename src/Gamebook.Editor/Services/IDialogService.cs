using System.Collections.Immutable;
using Avalonia.Controls;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Services;

public interface IDialogService
{
    Task ShowErrorAsync(string message, CancellationToken ct);

    Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken ct) =>
        Task.FromResult(false);

    Task<bool> ConfirmRenameCharacterAsync(CharacterName from, CharacterName to, int lineCount, CancellationToken ct) =>
        Task.FromResult(false);

    Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, int lineCount, CancellationToken ct) =>
        Task.FromResult(false);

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
