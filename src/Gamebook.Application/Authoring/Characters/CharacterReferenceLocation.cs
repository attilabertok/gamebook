using Gamebook.Domain.Entries;

namespace Gamebook.Application.Authoring.Characters;

public readonly record struct CharacterReferenceLocation(EntryId EntryId, int ParagraphIndex, int LineIndex);
