namespace Gamebook.Domain;

public readonly record struct EntryCode
{
    public EntryCode(string value)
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
            : throw new InvalidOperationException("EntryCode must be constructed before use.");
    } = null!;
}
