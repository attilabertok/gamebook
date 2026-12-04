namespace Gamebook.Domain.Errors;

public sealed record InvalidCharacterName(string Message) : ReaderErrorBase;
