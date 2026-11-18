using Gamebook.Domain.Ids;

namespace Gamebook.Domain.Messages;

public sealed partial record StartReading : ReaderMessage
{
    public StartReading(EntryId initialEntryId)
    {
        InitialEntryId = initialEntryId;
    }

    public EntryId InitialEntryId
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
