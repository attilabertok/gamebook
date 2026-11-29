using Gamebook.Domain.Ids;

namespace Gamebook.Application.Authoring;

public readonly record struct CharacterReferenceLocation(EntryId EntryId, int ParagraphIndex, int LineIndex);
