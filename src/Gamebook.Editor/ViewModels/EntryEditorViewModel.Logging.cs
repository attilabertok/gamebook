using Gamebook.Application.Authoring.Errors;
using GameBook.Common.Logging;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Editor.ViewModels;

public sealed partial class EntryEditorViewModel
{
    private readonly ILogger<EntryEditorViewModel> logger;

    private static ILogger<EntryEditorViewModel> ResolveLogger(ILogger<EntryEditorViewModel>? logger) => logger ?? NullLogger<EntryEditorViewModel>.Instance;

    private static InvalidOperationException DescribeExpectedFailure(InvalidOperationException exception, EditorError error) =>
        OperationFailureLogging.MarkExpected(exception, error.GetType().Name);

    private void LogEntrySaved(Entry entry)
    {
        if (logger.IsEnabled(LogLevel.Information))
        {
            EntrySaved(LogIdentifier.Fingerprint(entry.Id.Format()), entry.Paragraphs.Length, entry.Choices.Length);
        }
    }

    private void LogEntryRejected(EditorError error) => EntryRejected(error.GetType().Name);

    private void LogEntryDeleted(EntryId entry) => EntryDeleted(LogIdentifier.Fingerprint(entry.Format()));

    [LoggerMessage(EventId = 4001, Level = LogLevel.Information, Message = "Entry {EntryKey} saved with {ParagraphCount} paragraphs and {ChoiceCount} choices")]
    private partial void EntrySaved(string entryKey, int paragraphCount, int choiceCount);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Warning, Message = "Entry save rejected: {FailureKind}")]
    private partial void EntryRejected(string failureKind);

    [LoggerMessage(EventId = 4003, Level = LogLevel.Information, Message = "Entry {EntryKey} deleted")]
    private partial void EntryDeleted(string entryKey);
}
