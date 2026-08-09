namespace Gamebook.Infrastructure.Persistence.Entities;

internal sealed class GamebookConfigurationEntity
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    public string? StartAct { get; set; }

    public string? StartChapter { get; set; }

    public string? StartScene { get; set; }

    public string? StartEntryCode { get; set; }

    public EntryEntity? StartEntry { get; set; }
}
