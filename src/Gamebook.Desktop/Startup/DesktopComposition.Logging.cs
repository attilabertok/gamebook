using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.Infrastructure.Logging;
using Gamebook.UI.FeatureFlags;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.FeatureManagement;

namespace Gamebook.Desktop.Startup;

internal sealed partial class DesktopComposition
{
    private readonly ApplicationLogHost logging;
    private readonly ILogger<DesktopComposition> logger;

    internal DesktopComposition(
        Func<IFeatureDefinitionProvider> captureFeatureFlags,
        Action<IServiceProvider>? initializeDatabase = null)
        : this(ApplicationLogHost.Silent, captureFeatureFlags, initializeDatabase)
    {
    }

    internal DesktopComposition(
        ApplicationLogHost logging,
        Func<IFeatureDefinitionProvider>? captureFeatureFlags = null,
        Action<IServiceProvider>? initializeDatabase = null,
        Action<IServiceCollection>? configureServices = null)
    {
        databaseInitializer = initializeDatabase ?? InitializeDatabase;
        this.configureServices = configureServices;
        this.logging = logging;
        logger = logging.LoggerFactory.CreateLogger<DesktopComposition>();
        RecentBooks = new RecentBookHistory(RecentBookApplication.Reader, logging.LoggerFactory.CreateLogger<RecentBookHistory>());
        featureFlags = new(captureFeatureFlags ?? CaptureProcessFeatureFlags);
        mentionSyntax = new(() => ResolveMentionSyntaxAsync(featureFlags.Value));
    }

    internal static DesktopComposition Default { get; } = new(ApplicationLogHost.Silent);

    private IFeatureDefinitionProvider CaptureProcessFeatureFlags() => new EnvironmentFeatureDefinitionProvider(
        FeatureFlagRegistry.Definitions,
        Environment.GetEnvironmentVariable,
        logging.LoggerFactory.CreateLogger<EnvironmentFeatureDefinitionProvider>());

    [LoggerMessage(EventId = 1010, EventName = "StartupCompleted", Level = LogLevel.Debug, Message = "Application services initialized")]
    private partial void LogStartupCompleted();

    [LoggerMessage(EventId = 1011, EventName = "StartupFailed", Level = LogLevel.Error, Message = "Application services could not initialize")]
    private partial void LogStartupFailure(Exception exception);

    [LoggerMessage(EventId = 1012, EventName = "StartupCleanupFailed", Level = LogLevel.Warning, Message = "Application startup cleanup failed")]
    private partial void LogStartupCleanupFailure(Exception exception);
}
