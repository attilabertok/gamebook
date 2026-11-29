using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;

namespace Gamebook.UI.FeatureFlags;

public sealed partial class EnvironmentFeatureDefinitionProvider : IFeatureDefinitionProvider
{
    private readonly Dictionary<string, FeatureStatus> settings;

    public EnvironmentFeatureDefinitionProvider(
        IEnumerable<FeatureFlagDefinition> definitions,
        Func<string, string?> readEnvironment,
        ILogger<EnvironmentFeatureDefinitionProvider>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(readEnvironment);
        this.logger = ResolveLogger(logger);
        settings = definitions.ToDictionary(
            flag => flag.Name,
            flag => ReadStatus(flag, readEnvironment(flag.EnvironmentVariable)),
            StringComparer.Ordinal);
    }

    public Task<FeatureDefinition?> GetFeatureDefinitionAsync(string featureName) =>
        Task.FromResult(settings.TryGetValue(featureName, out var status) ? Describe(featureName, status) : null);

    public IAsyncEnumerable<FeatureDefinition> GetAllFeatureDefinitionsAsync() =>
        settings.Select(pair => Describe(pair.Key, pair.Value)).ToAsyncEnumerable();

    private static FeatureDefinition Describe(string name, FeatureStatus status) => new()
    {
        Name = name,
        Status = status,
        EnabledFor = status == FeatureStatus.Conditional ? [new FeatureFilterConfiguration { Name = "AlwaysOn" }] : [],
    };

    private FeatureStatus ReadStatus(FeatureFlagDefinition flag, string? value)
    {
        var setting = value?.Trim();
        if (string.Equals(setting, bool.TrueString, StringComparison.OrdinalIgnoreCase))
        {
            return FeatureStatus.Conditional;
        }

        if (setting is not null && !string.Equals(setting, bool.FalseString, StringComparison.OrdinalIgnoreCase))
        {
            InvalidFlagValue(flag.Name);
        }

        return FeatureStatus.Disabled;
    }
}
