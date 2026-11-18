using Gamebook.Domain.Ids;

namespace Gamebook.Application.Authoring;

internal static class ValidationIssueGuards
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
