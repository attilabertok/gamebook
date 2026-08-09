namespace Gamebook.Domain;

public readonly record struct ActId
{
    private readonly string _value = default!;
    private readonly bool _isInitialized;

    public ActId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = value;
        _isInitialized = true;
    }

    internal bool IsInitialized => _isInitialized;

    public string Value => _isInitialized
        ? _value
        : throw new InvalidOperationException("ActId must be constructed before use.");
}

public readonly record struct ChapterId
{
    private readonly string _value = default!;
    private readonly bool _isInitialized;

    public ChapterId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = value;
        _isInitialized = true;
    }

    internal bool IsInitialized => _isInitialized;

    public string Value => _isInitialized
        ? _value
        : throw new InvalidOperationException("ChapterId must be constructed before use.");
}

public readonly record struct SceneId
{
    private readonly string _value = default!;
    private readonly bool _isInitialized;

    public SceneId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = value;
        _isInitialized = true;
    }

    internal bool IsInitialized => _isInitialized;

    public string Value => _isInitialized
        ? _value
        : throw new InvalidOperationException("SceneId must be constructed before use.");
}

public readonly record struct EntryCode
{
    private readonly string _value = default!;
    private readonly bool _isInitialized;

    public EntryCode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        _value = value;
        _isInitialized = true;
    }

    internal bool IsInitialized => _isInitialized;

    public string Value => _isInitialized
        ? _value
        : throw new InvalidOperationException("EntryCode must be constructed before use.");
}

public readonly record struct EntryId
{
    private readonly ActId _act;
    private readonly ChapterId _chapter;
    private readonly SceneId _scene;
    private readonly EntryCode _code;
    private readonly bool _isInitialized;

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

        _act = act;
        _chapter = chapter;
        _scene = scene;
        _code = code;
        _isInitialized = true;
    }

    internal bool IsInitialized => _isInitialized
        && _act.IsInitialized
        && _chapter.IsInitialized
        && _scene.IsInitialized
        && _code.IsInitialized;

    public ActId Act => IsInitialized
        ? _act
        : throw new InvalidOperationException("EntryId must be constructed before use.");

    public ChapterId Chapter => IsInitialized
        ? _chapter
        : throw new InvalidOperationException("EntryId must be constructed before use.");

    public SceneId Scene => IsInitialized
        ? _scene
        : throw new InvalidOperationException("EntryId must be constructed before use.");

    public EntryCode Code => IsInitialized
        ? _code
        : throw new InvalidOperationException("EntryId must be constructed before use.");
}
