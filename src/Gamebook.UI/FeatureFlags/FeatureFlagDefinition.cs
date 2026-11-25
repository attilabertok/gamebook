namespace Gamebook.UI.FeatureFlags;

public sealed record FeatureFlagDefinition
{
    public FeatureFlagDefinition(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (!IsValidName(name))
        {
            throw new ArgumentException("Flag names must match [A-Z][A-Z0-9_]*.", nameof(name));
        }

        Name = name;
    }

    public string Name { get; }

    internal string EnvironmentVariable => $"GAMEBOOK_FEATURE_{Name}";

    private static bool IsValidName(string name) =>
        char.IsAsciiLetterUpper(name[0]) && name.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_');
}
