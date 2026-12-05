using System.Collections.Immutable;

namespace Gamebook.UI.FeatureFlags;

public static class FeatureFlagRegistry
{
    public static ImmutableArray<FeatureFlagDefinition> Definitions { get; } = [];
}
