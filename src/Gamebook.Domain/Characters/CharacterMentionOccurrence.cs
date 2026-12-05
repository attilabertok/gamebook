namespace Gamebook.Domain.Characters;

public sealed record CharacterMentionOccurrence(string Name, int Start, int Length, string? Alias = null)
{
    public string DisplayText => Alias ?? Name;
}
