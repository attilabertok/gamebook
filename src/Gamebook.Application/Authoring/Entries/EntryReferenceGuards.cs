using Gamebook.Domain.Entries;

namespace Gamebook.Application.Authoring.Entries;

internal static class EntryReferenceGuards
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
}
