using Gamebook.Domain.Ids;

namespace Gamebook.Application.Authoring;

public sealed record CharacterReference(string CharacterName, EntryId EntryId, int ParagraphIndex, int LineIndex, CharacterReferenceKind Kind, string Excerpt);
