using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Errors;

public sealed partial record EntryNotFound : ReaderErrorBase
{
    public EntryNotFound(EntryId id)
    {
        Id = id;
    }

    public EntryId Id
    {
        get;
        init
        {
            ValidateEntryId(value, nameof(value));
            field = value;
        }
    }

    private static void ValidateEntryId(EntryId entryId, string paramName)
    {
        if (!entryId.IsInitialized)
        {
            throw new ArgumentException(ErrorMessage.EntryIdMustNotBeDefault, paramName);
        }
    }
}
