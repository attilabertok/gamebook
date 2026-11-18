using Gamebook.Domain.Ids;

namespace Gamebook.Domain.Loads;

internal sealed record StartPendingReaderLoad(EntryId Target) : PendingReaderLoad(Target);
