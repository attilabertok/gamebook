namespace Gamebook.Application.Authoring;

public sealed record EntryReference
{
    public EntryReference(EntryId sourceEntryId, string choiceText)
    {
        SourceEntryId = sourceEntryId;
        ChoiceText = choiceText;
    }

    public EntryId SourceEntryId
    {
        get;
        init
        {
            EntryReferenceGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }

    public string ChoiceText
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;
}

file static class EntryReferenceGuards
{
    public static void ValidateEntryId(EntryId entryId, string paramName)
    {
        try
        {
            _ = entryId.Act;
        }
        catch (InvalidOperationException exception)
        {
            throw new ArgumentException("EntryId must not be default.", paramName, exception);
        }
    }
}
