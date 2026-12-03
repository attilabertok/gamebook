namespace Gamebook.Application.Authoring.Characters;

public sealed record CharacterReference(string CharacterName, CharacterReferenceLocation Location, CharacterReferenceKind Kind, string Excerpt);
