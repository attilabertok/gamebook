using Gamebook.Domain.Ids;

namespace Gamebook.Domain.Guards;

internal static partial class DomainGuards
{
    public static void ValidateEntryId(EntryId entryId, string paramName)
    {
        if (!entryId.IsInitialized)
        {
            throw new ArgumentException(ErrorMessage.EntryIdMustNotBeDefault, paramName);
        }
    }
}
