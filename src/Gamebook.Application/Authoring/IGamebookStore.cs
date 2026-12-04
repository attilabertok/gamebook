using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring;

public interface IGamebookStore
{
    Task<Result<Entry, EditorErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default);

    Task<Result<ImmutableArray<EntryId>, EditorErrorBase>> GetEntryIds(CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorErrorBase>> CreateEntryIfAbsent(Entry entry, CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorErrorBase>> SaveEntry(Entry entry, CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorErrorBase>> DeleteEntry(EntryId id, CancellationToken cancellationToken = default);

    Task<Result<ImmutableArray<Entry>, EditorErrorBase>> LoadEntries(CancellationToken cancellationToken = default);

    Task<Result<ImmutableArray<Character>, EditorErrorBase>> LoadCharacters(CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorErrorBase>> AddCharacter(Character character, CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorErrorBase>> SetCharacterColor(CharacterName name, NameColor color, CancellationToken cancellationToken = default);

    Task<Result<int, EditorErrorBase>> RenameCharacter(CharacterReferenceRename rename, CancellationToken cancellationToken = default);

    Task<Result<int, EditorErrorBase>> DeleteCharacter(CharacterName name, CancellationToken cancellationToken = default);

    Task<Result<int, EditorErrorBase>> CountCharacterLines(CharacterName name, CancellationToken cancellationToken = default);
}
