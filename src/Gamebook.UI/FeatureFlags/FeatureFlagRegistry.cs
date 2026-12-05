using System.Collections.Immutable;

namespace Gamebook.UI.FeatureFlags;

public static class FeatureFlagRegistry
{
    public const string CharacterMentionAliases = "CHARACTER_MENTION_ALIASES";

    public static ImmutableArray<FeatureFlagDefinition> Definitions { get; } =
    [

        // GBT-008: remove after the responsive choice editor is verified as permanent.
        new("CHOICE_LAYOUT"),

        // GBT-004: remove after host composition and legacy/alias acceptance checks pass.
        new(CharacterMentionAliases),
    ];
}
