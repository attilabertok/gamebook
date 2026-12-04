using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Reading.Loads;

internal abstract record PendingReaderLoadBase(EntryId Target);
