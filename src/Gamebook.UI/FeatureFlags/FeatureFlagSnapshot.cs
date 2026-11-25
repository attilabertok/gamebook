using System.Collections.Frozen;
using Microsoft.Extensions.Logging;

namespace Gamebook.UI.FeatureFlags;

public sealed partial class FeatureFlagSnapshot
{
    private readonly FrozenDictionary<string, bool> flags;

    private FeatureFlagSnapshot(FrozenDictionary<string, bool> flags) => this.flags = flags;

    public static FeatureFlagSnapshot FromEnvironment(ILogger logger) =>
        Create(FeatureFlagRegistry.Definitions, Environment.GetEnvironmentVariable, logger);

    public static FeatureFlagSnapshot Create(
        IEnumerable<FeatureFlagDefinition> definitions,
        Func<string, string?> readEnvironment,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(definitions);
        ArgumentNullException.ThrowIfNull(readEnvironment);
        var registry = definitions.ToDictionary(flag => flag.Name, StringComparer.Ordinal);
        return new FeatureFlagSnapshot(registry.ToFrozenDictionary(
            pair => pair.Key,
            pair => ReadValue(pair.Value, readEnvironment(pair.Value.EnvironmentVariable), logger),
            StringComparer.Ordinal));
    }

    public bool IsEnabled(string name) => flags.GetValueOrDefault(name);

    private static bool ReadValue(FeatureFlagDefinition flag, string? value, ILogger? logger)
    {
        var setting = value?.Trim();
        if (string.Equals(setting, bool.TrueString, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (setting is not null && !string.Equals(setting, bool.FalseString, StringComparison.OrdinalIgnoreCase))
        {
            LogInvalidValue(logger, flag.Name);
        }

        return false;
    }
}
