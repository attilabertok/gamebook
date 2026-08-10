namespace Gamebook.Domain;

public sealed record Choice
{
    public Choice(string text, EntryId target)
    {
        Text = text;
        Target = target;
    }

    public string Text
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value;
        }
    } = null!;

    public EntryId Target
    {
        get;
        init
        {
            DomainGuards.ValidateEntryId(value, nameof(value));
            field = value;
        }
    }
}
