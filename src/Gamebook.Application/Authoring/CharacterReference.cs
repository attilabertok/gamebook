namespace Gamebook.Application.Authoring;

public sealed record CharacterReference(string CharacterName, CharacterReferenceLocation Location, CharacterReferenceKind Kind, string Excerpt);
