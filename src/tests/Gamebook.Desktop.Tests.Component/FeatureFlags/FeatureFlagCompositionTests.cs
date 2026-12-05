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
    [Theory]
    [InlineData("true", "false", true, false)]
    [InlineData("false", "true", false, true)]
    public async Task Isolated_production_providers_follow_both_explicit_environment_flags(
        string aliasValue,
        string choiceLayoutValue,
        bool expectedAliases,
        bool expectedChoiceLayout)
    {
        using var directory = new FeatureFlagCompositionFixture();
        const string aliasVariable = "GAMEBOOK_FEATURE_CHARACTER_MENTION_ALIASES";
        const string choiceLayoutVariable = "GAMEBOOK_FEATURE_CHOICE_LAYOUT";
        var originalAliases = Environment.GetEnvironmentVariable(aliasVariable);
        var originalChoiceLayout = Environment.GetEnvironmentVariable(choiceLayoutVariable);

        try
        {
            Environment.SetEnvironmentVariable(aliasVariable, aliasValue);
            Environment.SetEnvironmentVariable(choiceLayoutVariable, choiceLayoutValue);
            Func<IFeatureDefinitionProvider> capture = () => new EnvironmentFeatureDefinitionProvider(
                FeatureFlagRegistry.Definitions,
                Environment.GetEnvironmentVariable);
            await using var reader = await DesktopComposition.CreateServiceProviderAsync(directory.Path, capture);
            await using var editor = await EditorComposition.CreateServiceProviderAsync(directory.Path, capture);

            FeatureFlagRegistry.Definitions.Select(definition => definition.Name).Should().Equal("CHOICE_LAYOUT", "CHARACTER_MENTION_ALIASES");
            (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(reader)).Should().BeFalse();
            (await FeatureFlagCompositionFixture.IsExampleEnabledAsync(editor)).Should().BeFalse();
            (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(reader)).Should().Be(expectedChoiceLayout);
            (await FeatureFlagCompositionFixture.IsChoiceLayoutEnabledAsync(editor)).Should().Be(expectedChoiceLayout);
            (await FeatureFlagCompositionFixture.IsMentionAliasesEnabledAsync(reader)).Should().Be(expectedAliases);
            (await FeatureFlagCompositionFixture.IsMentionAliasesEnabledAsync(editor)).Should().Be(expectedAliases);
            reader.GetRequiredService<MentionSyntax>().Should().Be(
                expectedAliases ? MentionSyntax.Aliases : MentionSyntax.Legacy);
            editor.GetRequiredService<MentionSyntax>().Should().Be(
                expectedAliases ? MentionSyntax.Aliases : MentionSyntax.Legacy);
        }
        finally
        {
            Environment.SetEnvironmentVariable(aliasVariable, originalAliases);
            Environment.SetEnvironmentVariable(choiceLayoutVariable, originalChoiceLayout);
        }
    }
}
