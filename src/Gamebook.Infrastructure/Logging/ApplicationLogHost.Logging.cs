using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Extensions.Logging;
using MelLogger = Microsoft.Extensions.Logging.ILogger;

namespace Gamebook.Infrastructure.Logging;

public static class ApplicationLogHost
{
    private const string SeqEndpoint = "http://localhost:5341";
    private const string LevelVariable = "GAMEBOOK_LOG_LEVEL";
    private static ILoggerFactory? bootstrapFactory;

    public static void Run(ApplicationKind application, string version, Action run)
    {
        SelfLog.Enable(_ => Debug.WriteLine("Gamebook logging transport reported an internal diagnostic."));
        var seq = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Seq(SeqEndpoint).CreateLogger();
        Log.Logger = ApplicationLogPolicy.Configure(new LoggerConfiguration(), application, version, Guid.NewGuid(), MinimumLevel())
            .WriteTo.Sink(new SafeDiagnosticSink(seq)).CreateLogger();
        bootstrapFactory = new SerilogLoggerFactory(Log.Logger, dispose: false);
        EventHandler<UnobservedTaskExceptionEventArgs> unobserved = (_, args) => OnUnobservedTaskException(application, args);
        TaskScheduler.UnobservedTaskException += unobserved;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        try
        {
            Log.Information("Application starting");
            run();
        }
        catch (Exception exception)
        {
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
            Log.Fatal(exception, "Application terminated unexpectedly");
            Log.CloseAndFlush();
            throw;
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= unobserved;
            AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
            Log.Information("Application shutting down");
            bootstrapFactory.Dispose();
            bootstrapFactory = null;
            Log.CloseAndFlush();
            SelfLog.Disable();
        }
    }

    public static void RegisterBookLogging(IServiceCollection services, string databasePath) =>
        services.AddLogging(builder => builder.AddSerilog(ApplicationLogPolicy.ForBook(Log.Logger, databasePath), dispose: false));

    public static MelLogger CreateLogger(string category) => bootstrapFactory?.CreateLogger(category) ?? NullLogger.Instance;

    public static Microsoft.Extensions.Logging.ILogger<T> CreateLogger<T>() => bootstrapFactory?.CreateLogger<T>() ?? NullLogger<T>.Instance;

    private static LogEventLevel MinimumLevel() =>
        Enum.TryParse<LogEventLevel>(Environment.GetEnvironmentVariable(LevelVariable), true, out var level) && Enum.IsDefined(level)
            ? level : LogEventLevel.Information;

    private static void OnUnobservedTaskException(ApplicationKind application, UnobservedTaskExceptionEventArgs args)
    {
        Log.Error(args.Exception, "Unobserved background task failed");
        if (application == ApplicationKind.Reader)
        {
            args.SetObserved();
        }
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
    {
        Log.Fatal(args.ExceptionObject as Exception, "Unhandled process exception; terminating: {IsTerminating}", args.IsTerminating);
        if (args.IsTerminating)
        {
            Log.CloseAndFlush();
        }
    }
}
