using Avalonia;
using GameBook.Common.Logging;
using Gamebook.Infrastructure.Logging;
using Gamebook.UI.Operations;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Startup;

public partial class App
{
    private readonly ILogger<App> applicationLogger;

    public App()
        : this(DesktopComposition.Default, NullLogger<App>.Instance)
    {
    }

    internal App(DesktopComposition composition, ILogger<App> applicationLogger, string? startupBaseDirectory = null)
    {
        this.composition = composition;
        this.applicationLogger = applicationLogger;
        this.startupBaseDirectory = startupBaseDirectory ?? AppContext.BaseDirectory;
    }

    internal static void Run(string[] args) =>
        ApplicationLogHost.Run(ApplicationKind.Reader, typeof(App).Assembly.GetName().Version?.ToString() ?? "unknown", host =>
            BuildAvaloniaApp(() => new App(new DesktopComposition(host), host.LoggerFactory.CreateLogger<App>())).StartWithClassicDesktopLifetime(args));

    private static InvalidOperationException DescribeStartupFailure(InvalidOperationException exception) =>
        OperationFailureLogging.MarkExpected(exception, "StartupServicesFailed");

    private void LogBookActivated(string databasePath) => BookActivated(LogIdentifier.Fingerprint(Path.GetFullPath(databasePath)));

    [LoggerMessage(EventId = 1001, Level = LogLevel.Information, Message = "Application window ready")]
    private partial void LogWindowReady();

    [LoggerMessage(EventId = 1002, Level = LogLevel.Information, Message = "Book activated: {BookId}")]
    private partial void BookActivated(string bookId);

    [LoggerMessage(EventId = 1003, Level = LogLevel.Error, Message = "Application resources could not be released during shutdown")]
    private partial void LogShutdownFailure(Exception exception);

    [LoggerMessage(EventId = 1004, Level = LogLevel.Error, Message = "The application window could not be shown during startup")]
    private partial void LogWindowPromotionFailure(Exception exception);

    [LoggerMessage(EventId = 1005, Level = LogLevel.Information, Message = "Startup host discarded")]
    private partial void LogStartupDiscarded();
}
