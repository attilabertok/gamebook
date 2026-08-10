namespace Gamebook.Domain;

public readonly record struct ActId
{
    public ActId(string value)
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
            : throw new InvalidOperationException("ActId must be constructed before use.");
    } = null!;
}
