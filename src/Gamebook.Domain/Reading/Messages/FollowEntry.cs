using Gamebook.Domain.Entries;

namespace Gamebook.Domain.Reading.Messages;

public sealed record FollowEntry : ReaderMessageBase
{
    public FollowEntry(EntryId target)
    {
        Target = target;
    }

    public EntryId Target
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
