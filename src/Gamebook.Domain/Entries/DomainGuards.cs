namespace Gamebook.Domain.Entries;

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
