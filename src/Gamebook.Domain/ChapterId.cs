namespace Gamebook.Domain;

public readonly record struct ChapterId
{
    public ChapterId(string value)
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
            : throw new InvalidOperationException("ChapterId must be constructed before use.");
    } = null!;
}
