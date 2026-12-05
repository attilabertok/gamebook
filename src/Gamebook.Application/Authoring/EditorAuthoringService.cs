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
    IGamebookStartEntryStore startEntryStore,
    MentionSyntax mentionSyntax = MentionSyntax.Legacy) : IEntryWriter
{
    private readonly IGamebookStore gamebookStore = gamebookStore ?? throw new ArgumentNullException(nameof(gamebookStore));
    private readonly IGamebookStartEntryStore startEntryStore = startEntryStore ?? throw new ArgumentNullException(nameof(startEntryStore));

    public MentionSyntax MentionSyntax { get; } = mentionSyntax;

    public Task<Result<Entry, EditorErrorBase>> SaveEntryAsync(SaveEntryCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        return EntryValidation.ValidateAndBuild(command).Match(
            onSuccess: entry => SaveValidatedEntryAsync(entry, cancellationToken),
            onFailure: error => Task.FromResult(Result<Entry, EditorErrorBase>.Failure(error)));
    }

    public Task<Result<Entry, EditorErrorBase>> CreatePlaceholderAsync(EntryId id, CancellationToken cancellationToken = default)
    {
        var command = new SaveEntryCommand(
            new EntryDraftIdentity(id.Act.Value, id.Chapter.Value, id.Scene.Value, id.Code.Value),
            string.Empty,
            ImmutableArray<SaveChoiceCommand>.Empty);

        return EntryValidation.ValidateAndBuild(command).Match(
            onSuccess: entry => CreatePlaceholderEntryAsync(entry, cancellationToken),
            onFailure: error => Task.FromResult(Result<Entry, EditorErrorBase>.Failure(error)));
    }

    public Task<Result<Unit, EditorErrorBase>> DeleteEntryAsync(EntryId id, CancellationToken cancellationToken = default) =>
        gamebookStore.DeleteEntry(id, cancellationToken);

    public Task<Result<ImmutableArray<Character>, EditorErrorBase>> LoadCharactersAsync(CancellationToken cancellationToken = default) =>
        gamebookStore.LoadCharacters(cancellationToken);

    public Task<Result<Unit, EditorErrorBase>> AddCharacterAsync(string? name, NameColor color, CancellationToken cancellationToken = default) =>
        ParseCharacterName(name).Match(
            onSuccess: characterName => gamebookStore.AddCharacter(new Character(characterName, color), cancellationToken),
            onFailure: error => Task.FromResult(Result<Unit, EditorErrorBase>.Failure(error)));

    public Task<Result<Unit, EditorErrorBase>> SetCharacterColorAsync(
        CharacterName name,
        NameColor color,
        CancellationToken cancellationToken = default) =>
        gamebookStore.SetCharacterColor(name, color, cancellationToken);

    public Task<Result<int, EditorErrorBase>> RenameCharacterAsync(
        CharacterName name,
        string? newName,
        CancellationToken cancellationToken = default) =>
        ParseCharacterName(newName).Match(
            onSuccess: characterName => gamebookStore.RenameCharacter(new CharacterReferenceRename(name, characterName, MentionSyntax), cancellationToken),
            onFailure: error => Task.FromResult(Result<int, EditorErrorBase>.Failure(error)));

    public Task<Result<int, EditorErrorBase>> DeleteCharacterAsync(CharacterName name, CancellationToken cancellationToken = default) =>
        gamebookStore.DeleteCharacter(name, cancellationToken);

    public Task<Result<int, EditorErrorBase>> CountCharacterLinesAsync(CharacterName name, CancellationToken cancellationToken = default) =>
        gamebookStore.CountCharacterLines(name, cancellationToken);

    public async Task<Result<CharacterReferenceIndex, EditorErrorBase>> LoadCharacterReferencesAsync(CancellationToken cancellationToken = default) =>
        (await gamebookStore.LoadEntries(cancellationToken)).Map(entries => CharacterReferenceIndex.Build(entries, MentionSyntax));

    public async Task<Result<CharacterUsageCounts, EditorErrorBase>> LoadCharacterUsageAsync(CharacterName name, CancellationToken cancellationToken = default) =>
        (await LoadCharacterReferencesAsync(cancellationToken)).Map(index => index.UsageFor(name.Value));

    public async Task<Result<ImmutableArray<ValidationIssue>, EditorErrorBase>> ValidateGamebookAsync(
        Option<EntryId> selectedStartEntryId,
        CancellationToken cancellationToken = default)
    {
        var configuredStartResult = await LoadStartEntryAsync(cancellationToken);
        return await configuredStartResult.Match(
            onSuccess: configuredStart => ResolveStartAndValidateAsync(configuredStart, selectedStartEntryId, cancellationToken),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorErrorBase>.Failure(error)));
    }

    private static Result<CharacterName, EditorErrorBase> ParseCharacterName(string? name) =>
        CharacterName.Create(name).Match(
            onSuccess: static characterName => Result<CharacterName, EditorErrorBase>.Success(characterName),
            onFailure: static error => Result<CharacterName, EditorErrorBase>.Failure(new InvalidCharacter(error.Message)));

    private static Result<Option<EntryId>, EditorErrorBase> MapStartEntryResult(
        Result<Option<EntryId>, ReaderErrorBase> result) =>
        result.Match(
            onSuccess: static startEntryId => Result<Option<EntryId>, EditorErrorBase>.Success(startEntryId),
            onFailure: static error => Result<Option<EntryId>, EditorErrorBase>.Failure(MapReaderError(error)));

    private static EditorErrorBase MapReaderError(ReaderErrorBase error) =>
        error switch
        {
            EntryNotFound notFound => new EntryDoesNotExist(notFound.Id),
            DatabaseFailure failure => new EditorDatabaseFailure(failure.Message),
            _ => new EditorDatabaseFailure(error.ToString() ?? ErrorMessage.UnknownReader),
        };

    private async Task<Result<Entry, EditorErrorBase>> SaveValidatedEntryAsync(Entry entry, CancellationToken cancellationToken = default) =>
        (await gamebookStore.SaveEntry(entry, cancellationToken)).Map(_ => entry);

    private async Task<Result<Entry, EditorErrorBase>> CreatePlaceholderEntryAsync(Entry entry, CancellationToken cancellationToken = default) =>
        (await gamebookStore.CreateEntryIfAbsent(entry, cancellationToken)).Map(_ => entry);

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorErrorBase>> ResolveStartAndValidateAsync(
        Option<EntryId> configuredStartEntryId,
        Option<EntryId> selectedStartEntryId,
        CancellationToken cancellationToken = default)
    {
        var validationStartResult = await configuredStartEntryId.Match(
            onSome: entryId => Task.FromResult(Result<EntryId, EditorErrorBase>.Success(entryId)),
            onNone: () => PersistSelectedStartEntryAsync(selectedStartEntryId, cancellationToken));

        return await validationStartResult.Match(
            onSuccess: startEntryId => ValidateWithStartAsync(startEntryId, cancellationToken),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorErrorBase>.Failure(error)));
    }

    private async Task<Result<EntryId, EditorErrorBase>> PersistSelectedStartEntryAsync(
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
                Task.FromResult(Result<EntryId, EditorErrorBase>.Failure(new StartEntrySelectionRequired())));
    }

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorErrorBase>> ValidateWithStartAsync(
        EntryId startEntryId,
        CancellationToken cancellationToken = default)
    {
        var entriesResult = await gamebookStore.LoadEntries(cancellationToken);
        return await entriesResult.Match(
            onSuccess: entries => ValidateEntriesAsync(startEntryId, entries, cancellationToken),
            onFailure: error => Task.FromResult(Result<ImmutableArray<ValidationIssue>, EditorErrorBase>.Failure(error)));
    }

    private async Task<Result<ImmutableArray<ValidationIssue>, EditorErrorBase>> ValidateEntriesAsync(
        EntryId startEntryId,
        ImmutableArray<Entry> entries,
        CancellationToken cancellationToken = default) =>
        (await gamebookStore.LoadCharacters(cancellationToken))
            .Map(characters => GamebookValidation.Validate(startEntryId, entries, characters, MentionSyntax));

    private async Task<Result<Option<EntryId>, EditorErrorBase>> LoadStartEntryAsync(CancellationToken cancellationToken = default) =>
        MapStartEntryResult(await startEntryStore.LoadStartEntry(cancellationToken));

    private async Task<Result<Option<EntryId>, EditorErrorBase>> SaveStartEntryAsync(
        Option<EntryId> startEntryId,
        CancellationToken cancellationToken = default) =>
        MapStartEntryResult(await startEntryStore.SaveStartEntry(startEntryId, cancellationToken));
}
