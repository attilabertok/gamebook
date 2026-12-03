using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Serilog;
using Serilog.Core;
using Serilog.Debugging;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace Gamebook.Infrastructure.Logging;

public sealed partial class ApplicationLogHost
{
    private const string SeqEndpoint = "http://localhost:5341";
    private const string LevelVariable = "GAMEBOOK_LOG_LEVEL";
    private readonly Serilog.ILogger provider;
    private readonly ILogger<ApplicationLogHost> logger;

    private ApplicationLogHost(Serilog.ILogger provider, ILoggerFactory loggerFactory)
    {
        this.provider = provider;
        LoggerFactory = loggerFactory;
        logger = loggerFactory.CreateLogger<ApplicationLogHost>();
    }

    public static ApplicationLogHost Silent { get; } = new(Logger.None, NullLoggerFactory.Instance);

    public ILoggerFactory LoggerFactory { get; }

    public static void Run(ApplicationKind application, string version, Action<ApplicationLogHost> run)
    {
        SelfLog.Enable(_ => Debug.WriteLine("Gamebook logging transport reported an internal diagnostic."));
        try
        {
            var seq = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Seq(SeqEndpoint).CreateLogger();
            var provider = ApplicationLogPolicy.Configure(new LoggerConfiguration(), application, version, Guid.NewGuid(), MinimumLevel())
                .WriteTo.Sink(new SafeDiagnosticSink(seq)).CreateLogger();
            Run(application, provider, run);
        }
        finally
        {
            SelfLog.Disable();
        }
    }

    public void RegisterBookLogging(IServiceCollection services, string databasePath) =>
        services.AddLogging(builder => builder.AddSerilog(ApplicationLogPolicy.ForBook(provider, databasePath), dispose: false));

    internal static void Run(ApplicationKind application, Logger provider, Action<ApplicationLogHost> run)
    {
        var factory = new SerilogLoggerFactory(provider, dispose: true);
        var host = new ApplicationLogHost(provider, factory);
        var shutdownGate = new Lock();
        var stopped = false;

        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        try
        {
            host.LogStarting();
            run(host);
            host.LogShuttingDown();
        }
        catch (Exception exception)
        {
            host.LogUnexpectedTermination(exception);
            Stop();
            throw;
        }
        finally
        {
            Stop();
        }

        return;

        void Stop()
        {
            lock (shutdownGate)
            {
                if (stopped)
                {
                    return;
                }

                stopped = true;
                TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;
                AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
                factory.Dispose();
            }
        }

        void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            host.LogUnobservedTaskFailure(args.Exception);
            if (application == ApplicationKind.Reader)
            {
                args.SetObserved();
            }
        }

        void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
        {
            host.LogUnhandledException(args.ExceptionObject as Exception, args.IsTerminating);
            if (args.IsTerminating)
            {
                Stop();
            }
        }
    }

    private static LogEventLevel MinimumLevel() =>
        Enum.TryParse<LogEventLevel>(Environment.GetEnvironmentVariable(LevelVariable), true, out var level) && Enum.IsDefined(level)
            ? level : LogEventLevel.Information;
}
