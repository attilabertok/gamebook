using System.Collections.Immutable;
using Gamebook.Domain;
using Gamebook.Domain.Ids;

namespace Gamebook.Application.Tests.Authoring;

public sealed partial class GamebookValidationTests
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
