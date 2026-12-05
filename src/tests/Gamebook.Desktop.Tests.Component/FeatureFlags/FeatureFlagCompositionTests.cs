using FluentAssertions;
using Gamebook.Desktop.Startup;
using Gamebook.Desktop.Testing.Common.FeatureFlags;
using Gamebook.Domain.Characters;
using Gamebook.Editor.Startup;
using Gamebook.UI.FeatureFlags;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Gamebook.Desktop.Tests.Component.FeatureFlags;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class FeatureFlagCompositionTests
{
    [Fact]
    public async Task Isolated_production_providers_follow_the_explicit_environment_flag()
    {
        using var directory = new FeatureFlagCompositionFixture();
        const string variable = "GAMEBOOK_FEATURE_CHARACTER_MENTION_ALIASES";
        var original = Environment.GetEnvironmentVariable(variable);

        try
        {
            Environment.SetEnvironmentVariable(variable, "true");
            Func<IFeatureDefinitionProvider> capture = () => new EnvironmentFeatureDefinitionProvider(
                FeatureFlagRegistry.Definitions,
                Environment.GetEnvironmentVariable);
            await using var reader = await DesktopComposition.CreateServiceProviderAsync(directory.Path, capture);
            await using var editor = await EditorComposition.CreateServiceProviderAsync(directory.Path, capture);

            FeatureFlagRegistry.Definitions.Select(definition => definition.Name).Should().Equal("CHOICE_LAYOUT", "CHARACTER_MENTION_ALIASES");
            (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(reader)).Should().BeFalse();
            (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(editor)).Should().BeFalse();
            (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(reader)).Should().BeFalse();
            (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(editor)).Should().BeFalse();
            (await FeatureFlagCompositionFixture.IsMentionAliasesEnabledAsync(reader)).Should().BeTrue();
            (await FeatureFlagCompositionFixture.IsMentionAliasesEnabledAsync(editor)).Should().BeTrue();
            reader.GetRequiredService<MentionSyntax>().Should().Be(MentionSyntax.Aliases);
            editor.GetRequiredService<MentionSyntax>().Should().Be(MentionSyntax.Aliases);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, original);
        }
    }
}
