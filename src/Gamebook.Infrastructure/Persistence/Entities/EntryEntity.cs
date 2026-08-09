namespace Gamebook.Infrastructure.Persistence.Entities;

internal sealed class EntryEntity
{
    public string Act { get; set; } = null!;

    public string Chapter { get; set; } = null!;

    public string Scene { get; set; } = null!;

    public string Code { get; set; } = null!;

    public List<ParagraphEntity> Paragraphs { get; set; } = [];

    public List<ChoiceEntity> SourceChoices { get; set; } = [];

    public List<ChoiceEntity> TargetChoices { get; set; } = [];

    public List<GamebookConfigurationEntity> ConfiguredStarts { get; set; } = [];
}
