using System.Collections.Immutable;

namespace Gamebook.UI.FeatureFlags;

public static class FeatureFlagRegistry
{
    public static ImmutableArray<FeatureFlagDefinition> Definitions { get; } =
    [

        // GBT-008: remove after the responsive choice editor is verified as permanent.
        new("CHOICE_LAYOUT"),
    ];
}
