using Gamebook.Domain.Ids;

namespace Gamebook.Domain.Loads;

internal sealed record RestartPendingReaderLoad(EntryId Target) : PendingReaderLoad(Target);
