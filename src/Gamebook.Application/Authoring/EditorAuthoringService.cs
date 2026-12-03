using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring;

public sealed partial class EditorAuthoringService(
    IGamebookStore gamebookStore,
    IGamebookStartEntryStore startEntryStore) : IEntryWriter
{
    private readonly IGamebookStore gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
    private readonly IGamebookStartEntryStore startEntryStore = startEntryStore ?? throw new ArgumentNullException(nameof(startEntryStore));

    public Task<Result<Entry, EditorError>> SaveEntryAsync(SaveEntryCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return EntryValidation.ValidateAndBuild(command).Match(
            onSuccess: entry => SaveValidatedEntryAsync(entry, cancellationToken),
            onFailure: error => Task.FromResult(Result<Entry, EditorError>.Failure(error)));
    }

    public Task<Result<Entry, EditorError>> CreatePlaceholderAsync(EntryId id, CancellationToken cancellationToken = default)
    {
        var command = new SaveEntryCommand(
            new EntryDraftIdentity(id.Act.Value, id.Chapter.Value, id.Scene.Value, id.Code.Value),
            string.Empty,
            ImmutableArray<SaveChoiceCommand>.Empty);

        return EntryValidation.ValidateAndBuild(command).Match(
            onSuccess: entry => CreatePlaceholderEntryAsync(entry, cancellationToken),
            onFailure: error => Task.FromResult(Result<Entry, EditorError>.Failure(error)));
    }

    public Task<Result<Unit, EditorError>> DeleteEntryAsync(EntryId id, CancellationToken cancellationToken = default) =>
        gamebookStore.DeleteEntry(id, cancellationToken);

    public Task<Result<ImmutableArray<Character>, EditorError>> LoadCharactersAsync(CancellationToken cancellationToken = default) =>
        gamebookStore.LoadCharacters(cancellationToken);

    public Task<Result<Unit, EditorError>> AddCharacterAsync(string? name, NameColor color, CancellationToken cancellationToken = default) =>
        ParseCharacterName(name).Match(
            onSuccess: characterName => gamebookStore.AddCharacter(new Character(characterName, color), cancellationToken),
            onFailure: error => Task.FromResult(Result<Unit, EditorError>.Failure(error)));

    public Task<Result<Unit, EditorError>> SetCharacterColorAsync(
        CharacterName name,
        NameColor color,
        CancellationToken cancellationToken = default) =>
        gamebookStore.SetCharacterColor(name, color, cancellationToken);

    public Task<Result<int, EditorError>> RenameCharacterAsync(
        CharacterName name,
        string? newName,
        CancellationToken cancellationToken = default) =>
        ParseCharacterName(newName).Match(
            onSuccess: characterName => gamebookStore.RenameCharacter(new CharacterReferenceRename(name, characterName), cancellationToken),
            onFailure: error => Task.FromResult(Result<int, EditorError>.Failure(error)));

    public Task<Result<int, EditorError>> DeleteCharacterAsync(CharacterName name, CancellationToken cancellationToken = default) =>
        gamebookStore.DeleteCharacter(name, cancellationToken);

    public Task<Result<int, EditorError>> CountCharacterLinesAsync(CharacterName name, CancellationToken cancellationToken = default) =>
        gamebookStore.CountCharacterLines(name, cancellationToken);

    public async Task<Result<CharacterReferenceIndex, EditorError>> LoadCharacterReferencesAsync(CancellationToken cancellationToken = default) =>
        (await gamebookStore.LoadEntries(cancellationToken)).Map(entries => CharacterReferenceIndex.Build(entries));

    public async Task<Result<CharacterUsageCounts, EditorError>> LoadCharacterUsageAsync(CharacterName name, CancellationToken cancellationToken = default) =>
        (await LoadCharacterReferencesAsync(cancellationToken)).Map(index => index.UsageFor(name.Value));

    public async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ValidateGamebookAsync(
        Option<EntryId> selectedStartEntryId,
        CancellationToken cancellationToken = default)
    {
        var configuredStartResult = await LoadStartEntryAsync(cancellationToken);
        return await configuredStartResult.Match(
            onSuccess: configuredStart => ResolveStartAndValidateAsync(configuredStart, selectedStartEntryId, cancellationToken),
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

    private async Task<Result<Entry, EditorError>> SaveValidatedEntryAsync(Entry entry, CancellationToken cancellationToken = default) =>
        (await gamebookStore.SaveEntry(entry, cancellationToken)).Map(_ => entry);

    private async Task<Result<Entry, EditorError>> CreatePlaceholderEntryAsync(Entry entry, CancellationToken cancellationToken = default) =>
        (await gamebookStore.CreateEntryIfAbsent(entry, cancellationToken)).Map(_ => entry);

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ResolveStartAndValidateAsync(
        Option<EntryId> configuredStartEntryId,
        Option<EntryId> selectedStartEntryId,
        CancellationToken cancellationToken = default)
    {
        var validationStartResult = await configuredStartEntryId.Match(
            onSome: entryId => Task.FromResult(Result<EntryId, EditorError>.Success(entryId)),
            onNone: () => PersistSelectedStartEntryAsync(selectedStartEntryId, cancellationToken));

        return await validationStartResult.Match(
            onSuccess: startEntryId => ValidateWithStartAsync(startEntryId, cancellationToken),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorError>.Failure(error)));
    }

    private async Task<Result<EntryId, EditorError>> PersistSelectedStartEntryAsync(
        Option<EntryId> selectedStartEntryId,
        CancellationToken cancellationToken = default)
    {
        return await selectedStartEntryId.Match(
            onSome: async entryId =>
            {
                var saveResult = await SaveStartEntryAsync(Option<EntryId>.Some(entryId), cancellationToken);
                return saveResult.Map(_ => entryId);
            },
            onNone: static () =>
                Task.FromResult(Result<EntryId, EditorError>.Failure(new StartEntrySelectionRequired())));
    }

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ValidateWithStartAsync(
        EntryId startEntryId,
        CancellationToken cancellationToken = default)
    {
        var entriesResult = await gamebookStore.LoadEntries(cancellationToken);
        return await entriesResult.Match(
            onSuccess: entries => ValidateEntriesAsync(startEntryId, entries, cancellationToken),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorError>.Failure(error)));
    }

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorError>> ValidateEntriesAsync(
        EntryId startEntryId,
        ImmutableArray<Entry> entries,
        CancellationToken cancellationToken = default) =>
        (await gamebookStore.LoadCharacters(cancellationToken))
            .Map(characters => GamebookValidation.Validate(startEntryId, entries, characters));

    private async Task<Result<Option<EntryId>, EditorError>> LoadStartEntryAsync(CancellationToken cancellationToken = default) =>
        MapStartEntryResult(await startEntryStore.LoadStartEntry(cancellationToken));

    private async Task<Result<Option<EntryId>, EditorError>> SaveStartEntryAsync(
        Option<EntryId> startEntryId,
        CancellationToken cancellationToken = default) =>
        MapStartEntryResult(await startEntryStore.SaveStartEntry(startEntryId, cancellationToken));
}
