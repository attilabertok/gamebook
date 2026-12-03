using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Authoring.Entries;

public interface IEntryWriter
{
    Task<Result<Entry, EditorError>> SaveEntryAsync(SaveEntryCommand command, CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorError>> DeleteEntryAsync(EntryId id, CancellationToken cancellationToken = default);
}
