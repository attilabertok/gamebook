using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring;

public interface IGamebookStore
{
    Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken cancellationToken = default);

    Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorError>> CreateEntryIfAbsent(Entry entry, CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorError>> DeleteEntry(EntryId id, CancellationToken cancellationToken = default);

    Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken cancellationToken = default);

    Task<Result<ImmutableArray<Character>, EditorError>> LoadCharacters(CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorError>> AddCharacter(Character character, CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorError>> SetCharacterColor(CharacterName name, NameColor color, CancellationToken cancellationToken = default);

    Task<Result<int, EditorError>> RenameCharacter(CharacterReferenceRename rename, CancellationToken cancellationToken = default);

    Task<Result<int, EditorError>> DeleteCharacter(CharacterName name, CancellationToken cancellationToken = default);

    Task<Result<int, EditorError>> CountCharacterLines(CharacterName name, CancellationToken cancellationToken = default);
}
