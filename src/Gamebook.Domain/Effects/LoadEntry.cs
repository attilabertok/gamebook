using Gamebook.Domain.Ids;

namespace Gamebook.Domain.Effects;

public sealed partial record LoadEntry : ReaderEffect
{
    public LoadEntry(EntryId id)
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
