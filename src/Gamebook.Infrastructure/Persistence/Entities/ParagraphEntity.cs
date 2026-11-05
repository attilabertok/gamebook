namespace Gamebook.Infrastructure.Persistence.Entities;

internal sealed class ParagraphEntity
{
    public const int TextMaxLength = 4000;

    public string Act { get; set; } = null!;

    public string Chapter { get; set; } = null!;

    public string Scene { get; set; } = null!;

    public string EntryCode { get; set; } = null!;

    public int Ordinal { get; set; }

    public string Text { get; set; } = null!;

    public EntryEntity Entry { get; set; } = null!;
}
