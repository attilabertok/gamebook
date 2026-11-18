namespace Gamebook.Application.Authoring.Errors;

public sealed record EditorDatabaseFailure(string Message) : EditorError;
