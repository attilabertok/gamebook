namespace Gamebook.Domain;

public abstract record ReaderEffect;

public sealed record LoadEntry : ReaderEffect
{
    private EntryId _id;

    public LoadEntry(EntryId id)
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
