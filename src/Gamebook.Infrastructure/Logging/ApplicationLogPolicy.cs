using GameBook.Common.Logging;
using Serilog;
using Serilog.Events;

namespace Gamebook.Infrastructure.Logging;

public static class ApplicationLogPolicy
{
    public static LoggerConfiguration Configure(
        LoggerConfiguration configuration,
        ApplicationKind application,
        string version,
        Guid sessionId,
        LogEventLevel minimumLevel = LogEventLevel.Information) => configuration
        .MinimumLevel.Is(minimumLevel)
        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
        .MinimumLevel.Override("System", LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Fatal)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", application == ApplicationKind.Reader ? "Gamebook.Reader" : "Gamebook.Editor")
        .Enrich.WithProperty("ApplicationVersion", version)
        .Enrich.WithProperty("SessionId", sessionId.ToString("N"));

    public static ILogger ForBook(ILogger logger, string databasePath) =>
        logger.ForContext("BookId", LogIdentifier.Fingerprint(Path.GetFullPath(databasePath)));
}
