namespace Gamebook.Domain.Entries;

public readonly record struct EntryId
{
    private readonly ActId act;
    private readonly ChapterId chapter;
    private readonly SceneId scene;
    private readonly EntryCode code;

    public EntryId(ActId act, ChapterId chapter, SceneId scene, EntryCode code)
    {
        if (!act.IsInitialized)
        {
            throw new ArgumentException("ActId must not be default.", nameof(act));
        }

        if (!chapter.IsInitialized)
        {
            throw new ArgumentException("ChapterId must not be default.", nameof(chapter));
        }

        if (!scene.IsInitialized)
        {
            throw new ArgumentException("SceneId must not be default.", nameof(scene));
        }

        if (!code.IsInitialized)
        {
            throw new ArgumentException("EntryCode must not be default.", nameof(code));
        }

        this.act = act;
        this.chapter = chapter;
        this.scene = scene;
        this.code = code;
        IsInitialized = true;
    }

    public ActId Act => IsInitialized
        ? act
        : throw new InvalidOperationException("EntryId must be constructed before use.");

    public ChapterId Chapter => IsInitialized
        ? chapter
        : throw new InvalidOperationException("EntryId must be constructed before use.");

    public SceneId Scene => IsInitialized
        ? scene
        : throw new InvalidOperationException("EntryId must be constructed before use.");

    public EntryCode Code => IsInitialized
        ? code
        : throw new InvalidOperationException("EntryId must be constructed before use.");

    internal bool IsInitialized => field
                                   && act.IsInitialized
                                   && chapter.IsInitialized
                                   && scene.IsInitialized
                                   && code.IsInitialized;

    public string Format() =>
        $"{Act.Value}/{Chapter.Value}/{Scene.Value}/{Code.Value}";

    public string FormatForDisplay() =>
        $"{Act.Value} / {Chapter.Value} / {Scene.Value} / {Code.Value}";
}
