using GameBook.Common.Logging;

namespace Gamebook.Domain.Entries;

public static class EntryIdFormatter
{
    public static string Format(EntryId? entryId) => entryId?.Format() ?? LogValues.NullValue;
}
