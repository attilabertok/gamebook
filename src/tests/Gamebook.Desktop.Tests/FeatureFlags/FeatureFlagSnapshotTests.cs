using FluentAssertions;
using Gamebook.Desktop.Tests.Logging;
using Gamebook.UI.FeatureFlags;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.FeatureFlags;

public sealed class FeatureFlagSnapshotTests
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
    public void Recognized_values_are_read_once_without_warnings(string? value, bool expected)
    {
        var logger = new RecordingLogger<FeatureFlagSnapshot>();
        var requested = new List<string>();
        string? ReadEnvironment(string key)
        {
            requested.Add(key);
            return value;
        }

        var snapshot = FeatureFlagSnapshot.Create([new(Example)], ReadEnvironment, logger);

        snapshot.IsEnabled(Example).Should().Be(expected);
        snapshot.IsEnabled(Example.ToLowerInvariant()).Should().BeFalse();
        snapshot.IsEnabled("UNKNOWN").Should().BeFalse();
        logger.Events.Should().BeEmpty();
        requested.Should().Equal(ExampleVariable);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("1")]
    [InlineData("yes")]
    [InlineData("true\0")]
    public void Malformed_values_leave_the_flag_off_and_generate_one_warning(string value)
    {
        var logger = new RecordingLogger<FeatureFlagSnapshot>();
        var snapshot = FeatureFlagSnapshot.Create([new(Example)], _ => value, logger);

        snapshot.IsEnabled(Example).Should().BeFalse();
        var warning = logger.Events.Should().ContainSingle().Which;
        warning.Level.Should().Be(LogLevel.Warning);
        warning.Properties["FlagName"].Should().Be(Example);
    }

    [Fact]
    public void Each_snapshot_keeps_its_own_registered_flags_and_values()
    {
        const string second = "ANOTHER_2";
        const string added = "ADDED";
        var definitions = new List<FeatureFlagDefinition> { new(Example), new(second) };
        var values = new Dictionary<string, string?> { [ExampleVariable] = "true", ["GAMEBOOK_FEATURE_ANOTHER_2"] = "false" };
        var initial = FeatureFlagSnapshot.Create(definitions, key => values.GetValueOrDefault(key));

        definitions.RemoveAt(0);
        definitions.Add(new(added));
        values["GAMEBOOK_FEATURE_ANOTHER_2"] = "true";
        values["GAMEBOOK_FEATURE_ADDED"] = "true";
        var restarted = FeatureFlagSnapshot.Create(definitions, key => values.GetValueOrDefault(key));

        initial.IsEnabled(Example).Should().BeTrue();
        initial.IsEnabled(second).Should().BeFalse();
        initial.IsEnabled(added).Should().BeFalse();
        restarted.IsEnabled(Example).Should().BeFalse();
        restarted.IsEnabled(second).Should().BeTrue();
        restarted.IsEnabled(added).Should().BeTrue();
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
        var create = () => FeatureFlagSnapshot.Create([new(name)], _ => null);
        create.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Duplicate_names_are_rejected_even_when_they_are_disabled()
    {
        var create = () => FeatureFlagSnapshot.Create([new(Example), new(Example)], _ => null);
        create.Should().Throw<ArgumentException>();
    }
}
