using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Reading.Loads;

internal sealed record FollowPendingReaderLoad(EntryId Target) : PendingReaderLoadBase(Target);
