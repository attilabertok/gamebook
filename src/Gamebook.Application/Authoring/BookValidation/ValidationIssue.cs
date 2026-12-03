using System.Diagnostics.CodeAnalysis;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring.BookValidation;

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

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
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

    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1513, Justification = WarningSuppression.Reason)]
    [SuppressMessage(WarningSuppression.Category, WarningSuppression.Rule.Sa1500, Justification = WarningSuppression.Reason)]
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
