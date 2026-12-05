using FluentAssertions;
using Gamebook.Desktop.Startup;
using Gamebook.Desktop.Testing.Common.FeatureFlags;
using Gamebook.Editor.Startup;
using Gamebook.UI.FeatureFlags;

namespace Gamebook.Desktop.Tests.Component.FeatureFlags;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class FeatureFlagCompositionTests
{
    [Theory]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task Production_providers_capture_choice_layout_and_leave_unregistered_features_disabled(
        string setting,
        bool expectedEnabled)
    {
        using var directory = new FeatureFlagCompositionFixture();
        static EnvironmentFeatureDefinitionProvider Capture(string value) =>
            new(FeatureFlagRegistry.Definitions, name => name == "GAMEBOOK_FEATURE_CHOICE_LAYOUT" ? value : null);
        await using var reader = new DesktopComposition(() => Capture(setting)).BuildDefaultProvider(directory.Path);
        await using var editor = new EditorComposition(() => Capture(setting)).BuildDefaultProvider(directory.Path);

        FeatureFlagRegistry.Definitions.Select(definition => definition.Name).Should().ContainSingle().Which.Should().Be("CHOICE_LAYOUT");
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(reader)).Should().BeFalse();
        (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(editor)).Should().BeFalse();
        (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(reader)).Should().Be(expectedEnabled);
        (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(editor)).Should().Be(expectedEnabled);
    }
}
