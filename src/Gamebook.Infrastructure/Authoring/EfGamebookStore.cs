using System.Collections.Immutable;
using System.Data.Common;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Infrastructure.Authoring;

public sealed partial class EfGamebookStore : IGamebookStore
{
    private readonly EfAuthoringPersistence storage;

    public EfGamebookStore(IDbContextFactory<GamebookDbContext> dbContextFactory, ILogger<EfGamebookStore>? logger = null)
        : this(new EfAuthoringPersistence(dbContextFactory), logger)
    {
    }

    internal EfGamebookStore(EfAuthoringPersistence storage, ILogger<EfGamebookStore>? logger)
    {
        this.storage = storage;
        this.logger = logger ?? NullLogger<EfGamebookStore>.Instance;
    }

    public Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadEntry(id, cancellationToken), TranslateFailure);

    public Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.GetEntryIds(cancellationToken), TranslateFailure);

    public Task<Result<Unit, EditorError>> CreateEntryIfAbsent(Entry entry, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.CreateEntryIfAbsent(entry, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.SaveEntry(entry, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<Unit, EditorError>> DeleteEntry(EntryId id, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.DeleteEntry(id, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadEntries(cancellationToken), TranslateFailure);

    public Task<Result<ImmutableArray<Character>, EditorError>> LoadCharacters(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadCharacters(cancellationToken), TranslateFailure);

    public Task<Result<Unit, EditorError>> AddCharacter(Character character, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.AddCharacter(character, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<Unit, EditorError>> SetCharacterColor(
        CharacterName name,
        NameColor color,
        CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.SetCharacterColor(name, color, cancellationToken), TranslateFailure);

    public Task<Result<int, EditorError>> RenameCharacter(
        CharacterReferenceRename rename,
        CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.RenameCharacter(rename, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<int, EditorError>> DeleteCharacter(CharacterName name, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.DeleteCharacter(name, cancellationToken), TranslateFailure);

    public Task<Result<int, EditorError>> CountCharacterLines(CharacterName name, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.CountCharacterLines(name, cancellationToken), TranslateFailure);

    private EditorError TranslateFailure(DbException exception, string operation)
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return new EditorDatabaseFailure(exception.GetBaseException().Message);
    }
}
