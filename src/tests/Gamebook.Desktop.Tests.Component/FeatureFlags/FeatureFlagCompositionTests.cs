using FluentAssertions;
using Gamebook.Desktop.Startup;
using Gamebook.Desktop.Testing.Common.FeatureFlags;
using Gamebook.Editor.Startup;
using Gamebook.UI.FeatureFlags;

namespace Gamebook.Desktop.Tests.Component.FeatureFlags;

public sealed class FeatureFlagCompositionTests
{
    [Fact]
    public async Task Production_providers_leave_unregistered_features_disabled()
    {
        using var directory = new FeatureFlagCompositionFixture();
        using var reader = DesktopComposition.CreateServiceProvider(directory.Path);
        using var editor = EditorComposition.CreateServiceProvider(directory.Path);

        FeatureFlagRegistry.Definitions.Select(definition => definition.Name).Should().ContainSingle().Which.Should().Be("CHOICE_LAYOUT");
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(reader)).Should().BeFalse();
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(editor)).Should().BeFalse();
        (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(reader)).Should().BeFalse();
        (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(editor)).Should().BeFalse();
    }
}
