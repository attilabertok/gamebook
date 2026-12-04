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

    public Task<Result<Entry, EditorErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadEntry(id, cancellationToken), TranslateFailure);

    public Task<Result<ImmutableArray<EntryId>, EditorErrorBase>> GetEntryIds(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.GetEntryIds(cancellationToken), TranslateFailure);

    public Task<Result<Unit, EditorErrorBase>> CreateEntryIfAbsent(Entry entry, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.CreateEntryIfAbsent(entry, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<Unit, EditorErrorBase>> SaveEntry(Entry entry, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.SaveEntry(entry, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<Unit, EditorErrorBase>> DeleteEntry(EntryId id, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.DeleteEntry(id, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<ImmutableArray<Entry>, EditorErrorBase>> LoadEntries(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadEntries(cancellationToken), TranslateFailure);

    public Task<Result<ImmutableArray<Character>, EditorErrorBase>> LoadCharacters(CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.LoadCharacters(cancellationToken), TranslateFailure);

    public Task<Result<Unit, EditorErrorBase>> AddCharacter(Character character, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.AddCharacter(character, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<Unit, EditorErrorBase>> SetCharacterColor(
        CharacterName name,
        NameColor color,
        CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.SetCharacterColor(name, color, cancellationToken), TranslateFailure);

    public Task<Result<int, EditorErrorBase>> RenameCharacter(
        CharacterReferenceRename rename,
        CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.RenameCharacter(rename, cancellationToken), TranslateFailure, DatabaseOperation.RootCause);

    public Task<Result<int, EditorErrorBase>> DeleteCharacter(CharacterName name, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.DeleteCharacter(name, cancellationToken), TranslateFailure);

    public Task<Result<int, EditorErrorBase>> CountCharacterLines(CharacterName name, CancellationToken cancellationToken = default) =>
        DatabaseOperation.HandleFailure(storage.CountCharacterLines(name, cancellationToken), TranslateFailure);

    private EditorErrorBase TranslateFailure(DbException exception, string operation)
    {
        LogDatabaseFailure(exception, operation, DatabaseDiagnosticCode.From(exception));
        return new EditorDatabaseFailure(exception.GetBaseException().Message);
    }
}
