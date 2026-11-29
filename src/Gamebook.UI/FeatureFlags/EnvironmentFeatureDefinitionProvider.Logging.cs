using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI.FeatureFlags;

public sealed partial class EnvironmentFeatureDefinitionProvider
{
    private readonly ILogger<EnvironmentFeatureDefinitionProvider> logger;

    private static ILogger<EnvironmentFeatureDefinitionProvider> ResolveLogger(ILogger<EnvironmentFeatureDefinitionProvider>? logger) =>
        logger ?? NullLogger<EnvironmentFeatureDefinitionProvider>.Instance;

    [LoggerMessage(EventId = 6020, Level = LogLevel.Warning, Message = "Ignoring invalid setting for feature flag {FlagName}. The feature is disabled.")]
    private partial void InvalidFlagValue(string flagName);
}
