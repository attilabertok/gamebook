namespace Gamebook.Domain;

public abstract record ReaderError;

public sealed record EntryNotFound : ReaderError
{
    private EntryId _id;

    public EntryNotFound(EntryId id)
    {
        Id = id;
    }

    public EntryId Id
    {
        get => _id;
        init
        {
            ValidateEntryId(value, nameof(value));
            _id = value;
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

public sealed record DatabaseFailure(string Message) : ReaderError;
