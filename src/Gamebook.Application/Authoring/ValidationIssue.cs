using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public enum ValidationSeverity
{
    Info,
    Warning,
    Error
}

public sealed record ValidationIssue
{
    private string _code = null!;
    private string _message = null!;
    private EntryId? _entryId;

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
        get => _code;
        init
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Code is required.", nameof(value));
            }

            _code = value;
        }
    }

    public string Message
    {
        get => _message;
        init
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException("Message is required.", nameof(value));
            }

            _message = value;
        }
    }

    public EntryId? EntryId
    {
        get => _entryId;
        init
        {
            if (value is { } entryId)
            {
                ValidationIssueGuards.ValidateEntryId(entryId, nameof(value));
            }

            _entryId = value;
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
