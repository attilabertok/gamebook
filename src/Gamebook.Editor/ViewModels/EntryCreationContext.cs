using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Editor.ViewModels;

public sealed record EntryCreationContext
{
    private EntryCreationContext(Option<ActId> act, Option<ChapterId> chapter, Option<SceneId> scene)
    {
        Act = act;
        Chapter = chapter;
        Scene = scene;
    }

    public static EntryCreationContext Empty { get; } = new(Option<ActId>.None(), Option<ChapterId>.None(), Option<SceneId>.None());

    public Option<ActId> Act { get; }

    public Option<ChapterId> Chapter { get; }

    public Option<SceneId> Scene { get; }

    public string DisplayText => string.Join(" / ", new[]
    {
        Act.Match(id => id.Value, () => string.Empty),
        Chapter.Match(id => id.Value, () => string.Empty),
        Scene.Match(id => id.Value, () => string.Empty),
    }.Where(value => !string.IsNullOrWhiteSpace(value)));

    public static EntryCreationContext ForAct(ActId act) => new(Option<ActId>.Some(act), Option<ChapterId>.None(), Option<SceneId>.None());

    public static EntryCreationContext ForChapter(ActId act, ChapterId chapter) => new(Option<ActId>.Some(act), Option<ChapterId>.Some(chapter), Option<SceneId>.None());

    public static EntryCreationContext ForScene(ActId act, ChapterId chapter, SceneId scene) => new(Option<ActId>.Some(act), Option<ChapterId>.Some(chapter), Option<SceneId>.Some(scene));

    public static EntryCreationContext From(EntryId id) => ForScene(id.Act, id.Chapter, id.Scene);

    public static EntryCreationContext FromDraft(string act, string chapter, string scene) =>
        string.IsNullOrWhiteSpace(act) ? Empty
        : string.IsNullOrWhiteSpace(chapter) ? ForAct(new ActId(act))
        : string.IsNullOrWhiteSpace(scene) ? ForChapter(new ActId(act), new ChapterId(chapter))
        : ForScene(new ActId(act), new ChapterId(chapter), new SceneId(scene));

    public EntryCreationContext NewChapter() => Act.Match(ForAct, () => Empty);

    public EntryCreationContext NewScene() => Act.Match(
        act => Chapter.Match(chapter => ForChapter(act, chapter), () => ForAct(act)),
        () => Empty);
}
