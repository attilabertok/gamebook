namespace Gamebook.Domain;

public readonly record struct SceneId
{
    public SceneId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        Value = value;
        IsInitialized = true;
    }

    internal bool IsInitialized { get; }

    public string Value
    {
        get => IsInitialized
            ? field
            : throw new InvalidOperationException("SceneId must be constructed before use.");
    } = null!;
}
