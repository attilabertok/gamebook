namespace Gamebook.Domain;

public abstract record ReaderMessage;

public sealed record StartReading : ReaderMessage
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
            throw new ArgumentException("EntryId must not be default.", paramName);
        }
    }
}

public sealed record FollowEntry : ReaderMessage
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
            throw new ArgumentException("EntryId must not be default.", paramName);
        }
    }
}

public sealed record GoBack : ReaderMessage;

public sealed record GoForward : ReaderMessage;

public sealed record Restart : ReaderMessage;

public sealed record EntryLoaded(Result<Entry, ReaderError> Result) : ReaderMessage;
