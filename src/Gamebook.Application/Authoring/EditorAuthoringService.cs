using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Application.Authoring;

public sealed partial class EditorAuthoringService(
    IGamebookStore gamebookStore,
    IGamebookStartEntryStore startEntryStore)
{
    private readonly IGamebookStore gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
    private readonly IGamebookStartEntryStore startEntryStore = startEntryStore ?? throw new ArgumentNullException(nameof(startEntryStore));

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

        return EntryValidation.ValidateAndBuild(command).Match(
            onSuccess: entry => CreatePlaceholderEntryAsync(entry, ct),
            onFailure: error => Task.FromResult(Result<Entry, EditorError>.Failure(error)));
    }

    public Task<Result<Unit, EditorError>> DeleteEntryAsync(EntryId id, CancellationToken ct) =>
        gamebookStore.DeleteEntry(id, ct);

    public Task<Result<ImmutableArray<Character>, EditorError>> LoadCharactersAsync(CancellationToken ct) =>
        gamebookStore.LoadCharacters(ct);

    public Task<Result<Unit, EditorError>> AddCharacterAsync(string? name, NameColor color, CancellationToken ct) =>
        ParseCharacterName(name).Match(
            onSuccess: characterName => gamebookStore.AddCharacter(new Character(characterName, color), ct),
            onFailure: error => Task.FromResult(Result<Unit, EditorError>.Failure(error)));

    public Task<Result<Unit, EditorError>> SetCharacterColorAsync(
        CharacterName name,
        NameColor color,
        CancellationToken ct) =>
        gamebookStore.SetCharacterColor(name, color, ct);

    public Task<Result<int, EditorError>> RenameCharacterAsync(
        CharacterName name,
        string? newName,
        CancellationToken ct) =>
        ParseCharacterName(newName).Match(
            onSuccess: characterName => gamebookStore.RenameCharacter(new CharacterReferenceRename(name, characterName), ct),
            onFailure: error => Task.FromResult(Result<int, EditorError>.Failure(error)));

    public Task<Result<int, EditorError>> DeleteCharacterAsync(CharacterName name, CancellationToken ct) =>
        gamebookStore.DeleteCharacter(name, ct);

    public Task<Result<int, EditorError>> CountCharacterLinesAsync(CharacterName name, CancellationToken ct) =>
        gamebookStore.CountCharacterLines(name, ct);

    public async Task<Result<CharacterReferenceIndex, EditorError>> LoadCharacterReferencesAsync(CancellationToken ct) =>
        (await gamebookStore.LoadEntries(ct)).Map(entries => CharacterReferenceIndex.Build(entries));

    public async Task<Result<CharacterUsageCounts, EditorError>> LoadCharacterUsageAsync(CharacterName name, CancellationToken ct) =>
        (await LoadCharacterReferencesAsync(ct)).Map(index => index.UsageFor(name.Value));

    public async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ValidateGamebookAsync(
        Option<EntryId> selectedStartEntryId,
        CancellationToken ct)
    {
        var configuredStartResult = await LoadStartEntryAsync(ct);
        return await configuredStartResult.Match(
            onSuccess: configuredStart => ResolveStartAndValidateAsync(configuredStart, selectedStartEntryId, ct),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorError>.Failure(error)));
    }

    private static Result<CharacterName, EditorError> ParseCharacterName(string? name) =>
        CharacterName.Create(name).Match(
            onSuccess: static characterName => Result<CharacterName, EditorError>.Success(characterName),
            onFailure: static error => Result<CharacterName, EditorError>.Failure(new InvalidCharacter(error.Message)));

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
            _ => new EditorDatabaseFailure(error.ToString() ?? ErrorMessage.UnknownReader),
        };

    private async Task<Result<Entry, EditorError>> SaveValidatedEntryAsync(Entry entry, CancellationToken ct) =>
        (await gamebookStore.SaveEntry(entry, ct)).Map(_ => entry);

    private async Task<Result<Entry, EditorError>> CreatePlaceholderEntryAsync(Entry entry, CancellationToken ct) =>
        (await gamebookStore.CreateEntryIfAbsent(entry, ct)).Map(_ => entry);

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
        CancellationToken ct)
    {
        var entriesResult = await gamebookStore.LoadEntries(ct);
        return await entriesResult.Match(
            onSuccess: entries => ValidateEntriesAsync(startEntryId, entries, ct),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorError>.Failure(error)));
    }

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ValidateEntriesAsync(
        EntryId startEntryId,
        ImmutableArray<Entry> entries,
        CancellationToken ct) =>
        (await gamebookStore.LoadCharacters(ct))
            .Map(characters => GamebookValidation.Validate(startEntryId, entries, characters));

    private async Task<Result<Option<EntryId>, EditorError>> LoadStartEntryAsync(CancellationToken ct) =>
        MapStartEntryResult(await startEntryStore.LoadStartEntry(ct));

    private async Task<Result<Option<EntryId>, EditorError>> SaveStartEntryAsync(
        Option<EntryId> startEntryId,
        CancellationToken ct) =>
        MapStartEntryResult(await startEntryStore.SaveStartEntry(startEntryId, ct));
}
