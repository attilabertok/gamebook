namespace Gamebook.Domain.Characters;

public sealed record CharacterMentionOccurrence(string Name, int Start, int Length)
{
    public CharacterMentionOccurrence(string name, int start, int length, string? alias)
        : this(name, start, length)
    {
        Alias = alias;
    }

    public string? Alias { get; init; }

    public string DisplayText => Alias ?? Name;
}
