using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Application.Authoring;

public interface IEntryWriter
{
    Task<Result<Entry, EditorError>> SaveEntryAsync(SaveEntryCommand command, CancellationToken cancellationToken = default);

    Task<Result<Unit, EditorError>> DeleteEntryAsync(EntryId id, CancellationToken cancellationToken = default);
}
