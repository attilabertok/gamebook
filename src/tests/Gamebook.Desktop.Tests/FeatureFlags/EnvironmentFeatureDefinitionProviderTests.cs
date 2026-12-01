using FluentAssertions;
using Gamebook.Desktop.Tests.Logging;
using Gamebook.UI.FeatureFlags;
using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;

namespace Gamebook.Desktop.Tests.FeatureFlags;

[Trait("Category", "Component")]
public sealed class EnvironmentFeatureDefinitionProviderTests
{
    private const string Example = "EXAMPLE";
    private const string ExampleVariable = "GAMEBOOK_FEATURE_EXAMPLE";

    [Theory]
    [InlineData(null, false)]
    [InlineData("true", true)]
    [InlineData("TRUE", true)]
    [InlineData(" \tTrUe\r\n", true)]
    [InlineData("false", false)]
    [InlineData("  FaLsE  ", false)]
    public async Task Recognized_values_are_read_once_without_warnings(string? value, bool expected)
    {
        var logger = new RecordingLogger<EnvironmentFeatureDefinitionProvider>();
        var requested = new List<string>();
        string? ReadEnvironment(string key)
        {
            requested.Add(key);
            return value;
        }

        var manager = CreateManager([new(Example)], ReadEnvironment, logger);
        var ct = TestContext.Current.CancellationToken;

        (await manager.IsEnabledAsync(Example, ct)).Should().Be(expected);
        (await manager.IsEnabledAsync(Example.ToLowerInvariant(), ct)).Should().BeFalse();
        (await manager.IsEnabledAsync("UNKNOWN", ct)).Should().BeFalse();
        logger.Events.Should().BeEmpty();
        requested.Should().Equal(ExampleVariable);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("1")]
    [InlineData("yes")]
    [InlineData("true\0")]
    public async Task Malformed_values_leave_the_flag_off_and_generate_one_warning(string value)
    {
        var logger = new RecordingLogger<EnvironmentFeatureDefinitionProvider>();
        var manager = CreateManager([new(Example)], _ => value, logger);

        (await manager.IsEnabledAsync(Example, TestContext.Current.CancellationToken)).Should().BeFalse();
        var warning = logger.Events.Should().ContainSingle().Which;
        warning.Level.Should().Be(LogLevel.Warning);
        warning.Properties["FlagName"].Should().Be(Example);
    }

    [Fact]
    public async Task Each_provider_keeps_its_own_registered_flags_and_values()
    {
        const string second = "ANOTHER_2";
        const string added = "ADDED";
        var definitions = new List<FeatureFlagDefinition> { new(Example), new(second) };
        var values = new Dictionary<string, string?> { [ExampleVariable] = "true", ["GAMEBOOK_FEATURE_ANOTHER_2"] = "false" };
        var initial = CreateManager(definitions, key => values.GetValueOrDefault(key));

        definitions.RemoveAt(0);
        definitions.Add(new(added));
        values["GAMEBOOK_FEATURE_ANOTHER_2"] = "true";
        values["GAMEBOOK_FEATURE_ADDED"] = "true";
        var restarted = CreateManager(definitions, key => values.GetValueOrDefault(key));
        var ct = TestContext.Current.CancellationToken;

        (await initial.GetFeatureNamesAsync(ct).ToArrayAsync(ct)).Should().BeEquivalentTo([Example, second]);
        (await initial.IsEnabledAsync(Example, ct)).Should().BeTrue();
        (await initial.IsEnabledAsync(second, ct)).Should().BeFalse();
        (await initial.IsEnabledAsync(added, ct)).Should().BeFalse();
        (await restarted.IsEnabledAsync(Example, ct)).Should().BeFalse();
        (await restarted.IsEnabledAsync(second, ct)).Should().BeTrue();
        (await restarted.IsEnabledAsync(added, ct)).Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("1EXAMPLE")]
    [InlineData("example")]
    [InlineData("EX-AM")]
    [InlineData("AÉ")]
    [InlineData("A\n")]
    public void Invalid_registry_names_are_rejected(string name)
    {
        var create = () => CreateManager([new(name)], _ => null);
        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Duplicate_names_are_rejected_even_when_they_are_disabled()
    {
        var create = () => CreateManager([new(Example), new(Example)], _ => null);
        create.Should().Throw<ArgumentException>();
    }

    private static IVariantFeatureManager CreateManager(
        IEnumerable<FeatureFlagDefinition> definitions,
        Func<string, string?> readEnvironment,
        ILogger<EnvironmentFeatureDefinitionProvider>? logger = null) =>
        new FeatureManager(new EnvironmentFeatureDefinitionProvider(definitions, readEnvironment, logger), new FeatureManagementOptions());
}
