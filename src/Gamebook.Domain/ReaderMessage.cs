namespace Gamebook.Domain;

public abstract record ReaderMessage;

public sealed record StartReading : ReaderMessage
{
    private EntryId _initialEntryId;

    public StartReading(EntryId initialEntryId)
    {
        InitialEntryId = initialEntryId;
    }

    public EntryId InitialEntryId
    {
        get => _initialEntryId;
        init
        {
            ValidateEntryId(value, nameof(value));
            _initialEntryId = value;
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
    private EntryId _target;

    public FollowEntry(EntryId target)
    {
        Target = target;
    }

    public EntryId Target
    {
        get => _target;
        init
        {
            ValidateEntryId(value, nameof(value));
            _target = value;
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
