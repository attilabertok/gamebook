using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Reading.Loads;

internal sealed record StartPendingReaderLoad(EntryId Target) : PendingReaderLoadBase(Target);
