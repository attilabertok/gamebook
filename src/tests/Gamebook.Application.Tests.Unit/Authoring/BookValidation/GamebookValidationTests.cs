using System.Collections.Immutable;
using Gamebook.Domain.Entries;

namespace Gamebook.Application.Tests.Unit.Authoring.BookValidation;

public partial class GamebookValidationTests
{
    private static string[] EntryCodes(ImmutableHashSet<EntryId> entryIds) =>
    [
        .. entryIds
            .Select(entryId => entryId.Code.Value)
            .Order(StringComparer.Ordinal)
    ];

    private static ImmutableDictionary<EntryId, Entry> CreateEntryMap(params Entry[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Id);
}
