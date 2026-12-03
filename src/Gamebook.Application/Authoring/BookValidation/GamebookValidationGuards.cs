using Gamebook.Domain.Entries;

namespace Gamebook.Application.Authoring.BookValidation;

internal static class GamebookValidationGuards
{
    public static void ValidateEntryId(EntryId entryId, string paramName)
    {
        try
        {
            _ = entryId.Act;
        }
        catch (InvalidOperationException exception)
        {
            throw new ArgumentException("EntryId must not be default.", paramName, exception);
        }
    }

    public static void ValidateEntries(ImmutableArray<Entry> entries, string paramName)
    {
        if (entries.IsDefault)
        {
            throw new ArgumentException("Collection must not be default.", paramName);
        }

        if (entries.Any(entry => entry is null))
        {
            throw new ArgumentException("Collection must not contain null items.", paramName);
        }
    }
}
