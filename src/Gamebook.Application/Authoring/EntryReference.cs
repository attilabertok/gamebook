using Gamebook.Domain;

namespace Gamebook.Application.Authoring;

public sealed record EntryReference
{
    private EntryId _sourceEntryId;
    private string _choiceText = null!;

    public EntryReference(EntryId sourceEntryId, string choiceText)
    {
        SourceEntryId = sourceEntryId;
        ChoiceText = choiceText;
    }

    public EntryId SourceEntryId
    {
        get => _sourceEntryId;
        init
        {
            EntryReferenceGuards.ValidateEntryId(value, nameof(value));
            _sourceEntryId = value;
        }
    }

    public string ChoiceText
    {
        get => _choiceText;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _choiceText = value;
        }
    }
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
