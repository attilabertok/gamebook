using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Infrastructure.Persistence.Entities;

namespace Gamebook.Infrastructure.Persistence;

internal static class EntryMapping
{
    public static Entry ToEntry(EntryEntity entity) =>
        new(
            CreateEntryId(entity.Act, entity.Chapter, entity.Scene, entity.Code),
            [
                .. entity.Paragraphs
                    .OrderBy(paragraph => paragraph.Ordinal)
                    .Select(paragraph => new Paragraph(paragraph.Text))
            ],
            [
                .. entity.SourceChoices
                    .OrderBy(choice => choice.Ordinal)
                    .Select(choice => new Choice(
                        choice.Text,
                        CreateEntryId(
                            choice.TargetAct,
                            choice.TargetChapter,
                            choice.TargetScene,
                            choice.TargetEntryCode)))
            ]);

    public static EntryId CreateEntryId(string act, string chapter, string scene, string code) =>
        new(new ActId(act), new ChapterId(chapter), new SceneId(scene), new EntryCode(code));
}
