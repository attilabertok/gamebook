using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.UI.FeatureFlags;

public sealed partial class EnvironmentFeatureDefinitionProvider
{
    private static void LogInvalidValue(ILogger? logger, string flagName) =>
        InvalidFlagValue(logger ?? NullLogger.Instance, flagName);

    [LoggerMessage(EventId = 6020, Level = LogLevel.Warning, Message = "Ignoring invalid setting for feature flag {FlagName}. The feature is disabled.")]
    private static partial void InvalidFlagValue(ILogger logger, string flagName);
}
