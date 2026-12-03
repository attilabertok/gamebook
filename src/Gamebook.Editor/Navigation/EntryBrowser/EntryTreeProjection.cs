using Gamebook.Domain.Entries;
using Gamebook.Editor.Entries;

namespace Gamebook.Editor.Navigation.EntryBrowser;

internal static class EntryTreeProjection
{
    public static IReadOnlyList<EntryTreeNodeViewModel> Build(IEnumerable<Entry> entries) =>
    [
        .. entries.OrderBy(entry => entry.Id.Act.Value, StringComparer.Ordinal)
            .GroupBy(entry => entry.Id.Act)
            .Select(act => new EntryTreeNodeViewModel(
                act.Key.Value,
                [
                    .. act.OrderBy(entry => entry.Id.Chapter.Value, StringComparer.Ordinal)
                        .GroupBy(entry => entry.Id.Chapter)
                        .Select(chapter => new EntryTreeNodeViewModel(
                            chapter.Key.Value,
                            [
                                .. chapter.OrderBy(entry => entry.Id.Scene.Value, StringComparer.Ordinal)
                                    .GroupBy(entry => entry.Id.Scene)
                                    .Select(scene => new EntryTreeNodeViewModel(
                                        scene.Key.Value,
                                        [
                                            .. scene.OrderBy(entry => entry.Id.Code.Value, StringComparer.Ordinal)
                                                .Select(entry => new EntryTreeNodeViewModel(entry.Id.Code.Value, [], entry.Id, entry.Paragraphs.IsEmpty)
                                                {
                                                    CreationContext = EntryCreationContext.From(entry.Id),
                                                })
                                        ])
                                    {
                                        CreationContext = EntryCreationContext.ForScene(act.Key, chapter.Key, scene.Key),
                                    })
                            ])
                        {
                            CreationContext = EntryCreationContext.ForChapter(act.Key, chapter.Key),
                        })
                ])
            {
                CreationContext = EntryCreationContext.ForAct(act.Key),
            })
    ];
}
