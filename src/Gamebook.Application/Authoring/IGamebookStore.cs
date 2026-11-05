using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Application.Authoring;

public interface IGamebookStore
{
    Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken ct);

    Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken ct);

    Task<Result<Unit, EditorError>> CreateEntryIfAbsent(Entry entry, CancellationToken ct);

    Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken ct);

    Task<Result<Unit, EditorError>> DeleteEntry(EntryId id, CancellationToken ct);

    Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken ct);

    Task<Result<ImmutableArray<Character>, EditorError>> LoadCharacters(CancellationToken ct);

    Task<Result<Unit, EditorError>> AddCharacter(Character character, CancellationToken ct);

    Task<Result<Unit, EditorError>> SetCharacterColor(CharacterName name, NameColor color, CancellationToken ct);

    Task<Result<int, EditorError>> RenameCharacter(CharacterName from, CharacterName to, CancellationToken ct);

    Task<Result<int, EditorError>> DeleteCharacter(CharacterName name, CancellationToken ct);

    Task<Result<int, EditorError>> CountCharacterLines(CharacterName name, CancellationToken ct);
}
