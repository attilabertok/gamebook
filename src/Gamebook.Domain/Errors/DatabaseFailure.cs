namespace Gamebook.Domain.Errors;

public sealed record DatabaseFailure(string Message) : ReaderErrorBase;
