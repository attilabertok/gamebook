namespace Gamebook.Application.Authoring;

public enum ValidationSeverity
{
    Info,
    Warning,
    Error
}

public sealed record ValidationIssue
{
    public ValidationIssue(
        ValidationSeverity severity,
        string code,
        string message,
        EntryId? entryId = null)
    {
        Severity = severity;
        Code = code;
        Message = message;
        EntryId = entryId;
    }

    public ValidationSeverity Severity { get; init; }

    public string Code
    {
        get;
        init
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Code is required.", nameof(value));
            }

            field = value;
        }
    } = null!;

    public string Message
    {
        get;
        init
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Message is required.", nameof(value));
            }

            field = value;
        }
    } = null!;

    public EntryId? EntryId
    {
        get;
        init
        {
            if (value is { } entryId)
            {
                ValidationIssueGuards.ValidateEntryId(entryId, nameof(value));
            }

            field = value;
        }
    }
}

file static class ValidationIssueGuards
{
    public static void ValidateEntryId(EntryId entryId, string paramName)
    {
        try
        {
            _ = entryId.Act;
        }
        catch (InvalidOperationException exception)
        {
            throw new ArgumentException("EntryId must not be default.", paramName, exception);
        }
    }
}
