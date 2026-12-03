using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using GameBook.Common.Logging;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Editor.Services;

internal sealed partial class LoggingEntryWriter(EditorAuthoringService authoring, ILogger<LoggingEntryWriter>? logger = null) : IEntryWriter
{
    private readonly ILogger<LoggingEntryWriter> logger = logger ?? NullLogger<LoggingEntryWriter>.Instance;

    public async Task<Result<Entry, EditorError>> SaveEntryAsync(SaveEntryCommand command, CancellationToken cancellationToken = default)
    {
        var result = await authoring.SaveEntryAsync(command, cancellationToken);
        return result.Match(
            entry =>
            {
                if (logger.IsEnabled(LogLevel.Information))
                {
                    EntrySaved(LogIdentifier.Fingerprint(entry.Id.Format()), entry.Paragraphs.Length, entry.Choices.Length);
                }

                return result;
            },
            error =>
            {
                EntryRejected(error.GetType().Name);
                return result;
            });
    }

    public async Task<Result<Unit, EditorError>> DeleteEntryAsync(EntryId id, CancellationToken cancellationToken = default)
    {
        var result = await authoring.DeleteEntryAsync(id, cancellationToken);
        return result.Map(deleted =>
        {
            if (logger.IsEnabled(LogLevel.Information))
            {
                EntryDeleted(LogIdentifier.Fingerprint(id.Format()));
            }

            return deleted;
        });
    }

    [LoggerMessage(EventId = 4001, Level = LogLevel.Information, Message = "Entry {EntryKey} saved with {ParagraphCount} paragraphs and {ChoiceCount} choices")]
    private partial void EntrySaved(string entryKey, int paragraphCount, int choiceCount);

    [LoggerMessage(EventId = 4002, Level = LogLevel.Warning, Message = "Entry save rejected: {FailureKind}")]
    private partial void EntryRejected(string failureKind);

    [LoggerMessage(EventId = 4003, Level = LogLevel.Information, Message = "Entry {EntryKey} deleted")]
    private partial void EntryDeleted(string entryKey);
}
