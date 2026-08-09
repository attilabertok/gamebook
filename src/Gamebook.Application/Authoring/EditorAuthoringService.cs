using System.Collections.Immutable;
using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public sealed class EditorAuthoringService
{
    private readonly IGamebookStore _gamebookStore;
    private readonly IGamebookStartEntryStore _startEntryStore;

    public EditorAuthoringService(
        IGamebookStore gamebookStore,
        IGamebookStartEntryStore startEntryStore)
    {
        _gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
        _startEntryStore = startEntryStore ?? throw new ArgumentNullException(nameof(startEntryStore));
    }

    public Task<Result<Entry, EditorError>> SaveEntryAsync(SaveEntryCommand command, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(command);

        return EntryValidation.ValidateAndBuild(command).Match(
            onSuccess: entry => SaveValidatedEntryAsync(entry, ct),
            onFailure: error => Task.FromResult(Result<Entry, EditorError>.Failure(error)));
    }

    public Task<Result<Entry, EditorError>> CreatePlaceholderAsync(EntryId id, CancellationToken ct)
    {
        var command = new SaveEntryCommand(
            id.Act.Value,
            id.Chapter.Value,
            id.Scene.Value,
            id.Code.Value,
            string.Empty,
            ImmutableArray<SaveChoiceCommand>.Empty);

        return SaveEntryAsync(command, ct);
    }

    public async Task<Result<Unit, EditorError>> DeleteEntryAsync(EntryId id, CancellationToken ct)
    {
        var inboundReferencesResult = await _gamebookStore.GetInboundReferences(id, ct);
        return await inboundReferencesResult.Match(
            onSuccess: inboundReferences => DeleteUnreferencedEntryAsync(id, inboundReferences, ct),
            onFailure: error => Task.FromResult(Result<Unit, EditorError>.Failure(error)));
    }

    public async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ValidateGamebookAsync(
        Option<EntryId> selectedStartEntryId,
        CancellationToken ct)
    {
        var configuredStartResult = await LoadStartEntryAsync(ct);
        return await configuredStartResult.Match(
            onSuccess: configuredStart => ResolveStartAndValidateAsync(configuredStart, selectedStartEntryId, ct),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorError>.Failure(error)));
    }

    private async Task<Result<Entry, EditorError>> SaveValidatedEntryAsync(Entry entry, CancellationToken ct)
    {
        foreach (var target in entry.Choices.Select(choice => choice.Target).Distinct())
        {
            if (target == entry.Id)
            {
                continue;
            }

            var missingTargetOrFailure = (await _gamebookStore.EntryExists(target, ct)).Match<EditorError?>(
                onSuccess: exists => exists ? null : new EntryDoesNotExist(target),
                onFailure: static error => error);

            if (missingTargetOrFailure is { } error)
            {
                return Result<Entry, EditorError>.Failure(error);
            }
        }

        return (await _gamebookStore.SaveEntry(entry, ct)).Map(_ => entry);
    }

    private async Task<Result<Unit, EditorError>> DeleteUnreferencedEntryAsync(
        EntryId id,
        ImmutableArray<EntryReference> inboundReferences,
        CancellationToken ct)
    {
        if (!inboundReferences.IsEmpty)
        {
            return Result<Unit, EditorError>.Failure(new EntryHasInboundReferences(id, inboundReferences));
        }

        var configuredStartResult = await LoadStartEntryAsync(ct);
        return await configuredStartResult.Match(
            onSuccess: startEntryId => IsConfiguredStart(startEntryId, id)
                ? Task.FromResult(Result<Unit, EditorError>.Failure(new EntryIsConfiguredStart(id)))
                : _gamebookStore.DeleteEntry(id, ct),
            onFailure: error => Task.FromResult(Result<Unit, EditorError>.Failure(error)));
    }

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ResolveStartAndValidateAsync(
        Option<EntryId> configuredStartEntryId,
        Option<EntryId> selectedStartEntryId,
        CancellationToken ct)
    {
        var validationStartResult = await configuredStartEntryId.Match(
            onSome: entryId => Task.FromResult(Result<EntryId, EditorError>.Success(entryId)),
            onNone: () => PersistSelectedStartEntryAsync(selectedStartEntryId, ct));

        return await validationStartResult.Match(
            onSuccess: startEntryId => ValidateWithStartAsync(startEntryId, ct),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorError>.Failure(error)));
    }

    private async Task<Result<EntryId, EditorError>> PersistSelectedStartEntryAsync(
        Option<EntryId> selectedStartEntryId,
        CancellationToken ct)
    {
        return await selectedStartEntryId.Match(
            onSome: async entryId =>
            {
                var saveResult = await SaveStartEntryAsync(Option<EntryId>.Some(entryId), ct);
                return saveResult.Map(_ => entryId);
            },
            onNone: static () =>
                Task.FromResult(Result<EntryId, EditorError>.Failure(new StartEntrySelectionRequired())));
    }

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ValidateWithStartAsync(
        EntryId startEntryId,
        CancellationToken ct) =>
        (await _gamebookStore.LoadEntries(ct)).Map(entries => GamebookValidation.Validate(startEntryId, entries));

    private async Task<Result<Option<EntryId>, EditorError>> LoadStartEntryAsync(CancellationToken ct) =>
        MapStartEntryResult(await _startEntryStore.LoadStartEntry(ct));

    private async Task<Result<Option<EntryId>, EditorError>> SaveStartEntryAsync(
        Option<EntryId> startEntryId,
        CancellationToken ct) =>
        MapStartEntryResult(await _startEntryStore.SaveStartEntry(startEntryId, ct));

    private static Result<Option<EntryId>, EditorError> MapStartEntryResult(
        Result<Option<EntryId>, ReaderError> result) =>
        result.Match(
            onSuccess: static startEntryId => Result<Option<EntryId>, EditorError>.Success(startEntryId),
            onFailure: static error => Result<Option<EntryId>, EditorError>.Failure(MapReaderError(error)));

    private static EditorError MapReaderError(ReaderError error) =>
        error switch
        {
            EntryNotFound notFound => new EntryDoesNotExist(notFound.Id),
            DatabaseFailure failure => new EditorDatabaseFailure(failure.Message),
            _ => new EditorDatabaseFailure(error.ToString() ?? "Unknown reader error.")
        };

    private static bool IsConfiguredStart(Option<EntryId> configuredStartEntryId, EntryId candidate) =>
        configuredStartEntryId.Match(
            onSome: entryId => entryId == candidate,
            onNone: static () => false);
}
