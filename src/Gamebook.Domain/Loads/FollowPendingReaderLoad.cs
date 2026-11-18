using Gamebook.Domain.Ids;

namespace Gamebook.Domain.Loads;

internal sealed record FollowPendingReaderLoad(EntryId Target) : PendingReaderLoad(Target);
