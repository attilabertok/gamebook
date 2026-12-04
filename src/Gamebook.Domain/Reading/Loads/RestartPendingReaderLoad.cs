using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Reading.Loads;

internal sealed record RestartPendingReaderLoad(EntryId Target) : PendingReaderLoadBase(Target);
