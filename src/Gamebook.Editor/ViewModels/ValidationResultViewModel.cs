using Gamebook.Application.Authoring.BookValidation;
using Gamebook.Domain.Entries;

namespace Gamebook.Editor.ViewModels;

public sealed record ValidationResultViewModel(ValidationIssue Issue)
{
    public ValidationSeverity Severity => Issue.Severity;

    public string Code => Issue.Code;

    public string Message => Issue.Message;

    public EntryId? EntryId => Issue.EntryId;

    public bool CanOpenEntry => EntryId is not null;

    public string EntryDisplayText => EntryId is { } entryId
        ? entryId.FormatForDisplay()
        : "—";
}
