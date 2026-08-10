namespace Gamebook.Domain;

public sealed record Paragraph
{
    public Paragraph(string text)
    {
        Text = text;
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
}
