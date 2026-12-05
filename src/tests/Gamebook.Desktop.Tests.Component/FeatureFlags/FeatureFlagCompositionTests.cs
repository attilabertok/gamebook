using FluentAssertions;
using Gamebook.Desktop.Startup;
using Gamebook.Desktop.Testing.Common.FeatureFlags;
using Gamebook.Editor.Startup;
using Gamebook.UI.FeatureFlags;

namespace Gamebook.Desktop.Tests.Component.FeatureFlags;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class FeatureFlagCompositionTests
{
    [Fact]
    public async Task Production_providers_leave_unregistered_features_disabled()
    {
        using var directory = new FeatureFlagCompositionFixture();
        static EnvironmentFeatureDefinitionProvider Capture() =>
            new(FeatureFlagRegistry.Definitions, name => name == "GAMEBOOK_FEATURE_EXAMPLE" ? "true" : null);
        await using var reader = new DesktopComposition(Capture).BuildDefaultProvider(directory.Path);
        await using var editor = new EditorComposition(Capture).BuildDefaultProvider(directory.Path);

        FeatureFlagRegistry.Definitions.Should().BeEmpty();
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(reader)).Should().BeFalse();
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(editor)).Should().BeFalse();
    }
}
