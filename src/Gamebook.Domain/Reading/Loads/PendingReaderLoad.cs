using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Reading.Loads;

internal abstract record PendingReaderLoad(EntryId Target);
