using Gamebook.Domain.Ids;

namespace Gamebook.Domain.Loads;

internal abstract record PendingReaderLoad(EntryId Target);
