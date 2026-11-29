using Gamebook.Infrastructure.Logging;
using Gamebook.UI.FeatureFlags;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;

namespace Gamebook.Desktop;

internal sealed partial class DesktopComposition
{
    private static IFeatureDefinitionProvider CaptureProcessFeatureFlags() => new EnvironmentFeatureDefinitionProvider(
        FeatureFlagRegistry.Definitions,
        Environment.GetEnvironmentVariable,
        ApplicationLogHost.CreateLogger<EnvironmentFeatureDefinitionProvider>());

    private static void ConfigureLogging(IServiceCollection services, string databasePath) => ApplicationLogHost.RegisterBookLogging(services, databasePath);

    private static void LogStartupCompleted() => StartupCompleted(ApplicationLogHost.CreateLogger("Gamebook.Desktop.DesktopComposition"));

    private static void LogStartupFailure(Exception exception) => StartupFailed(ApplicationLogHost.CreateLogger("Gamebook.Desktop.DesktopComposition"), exception);

    private static void LogStartupCleanupFailure(Exception exception) => StartupCleanupFailed(ApplicationLogHost.CreateLogger("Gamebook.Desktop.DesktopComposition"), exception);

    [LoggerMessage(EventId = 1010, Level = LogLevel.Debug, Message = "Application services initialized")]
    private static partial void StartupCompleted(ILogger logger);

    [LoggerMessage(EventId = 1011, Level = LogLevel.Error, Message = "Application services could not initialize")]
    private static partial void StartupFailed(ILogger logger, Exception exception);

    [LoggerMessage(EventId = 1012, Level = LogLevel.Warning, Message = "Application startup cleanup failed")]
    private static partial void StartupCleanupFailed(ILogger logger, Exception exception);
}
