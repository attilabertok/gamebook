namespace Gamebook.Application.Authoring;

public abstract record EntryValidationIssue(string Code, string Message);
