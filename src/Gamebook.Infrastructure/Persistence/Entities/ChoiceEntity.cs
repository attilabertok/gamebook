namespace Gamebook.Infrastructure.Persistence.Entities;

internal sealed class ChoiceEntity
{
    public string SourceAct { get; set; } = null!;

    public string SourceChapter { get; set; } = null!;

    public string SourceScene { get; set; } = null!;

    public string SourceEntryCode { get; set; } = null!;

    public int Ordinal { get; set; }

    public string Text { get; set; } = null!;

    public string TargetAct { get; set; } = null!;

    public string TargetChapter { get; set; } = null!;

    public string TargetScene { get; set; } = null!;

    public string TargetEntryCode { get; set; } = null!;

    public EntryEntity SourceEntry { get; set; } = null!;

    public EntryEntity TargetEntry { get; set; } = null!;
}
