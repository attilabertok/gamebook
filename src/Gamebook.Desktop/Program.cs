using System.Diagnostics;
using Avalonia;
using Serilog;
using Serilog.Debugging;

namespace Gamebook.Desktop;

internal class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        SelfLog.Enable(message => Debug.WriteLine(message));

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .Enrich.FromLogContext()
            .Enrich.WithProperty("Application", "Gamebook")
            .WriteTo.Seq("http://localhost:5341")
            .CreateLogger();

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error(
                e.Exception,
                "Unobserved task exception");

            e.SetObserved();
        };

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Log.Fatal(
                e.ExceptionObject as Exception,
                "Unhandled AppDomain exception. Terminating: {IsTerminating}",
                e.IsTerminating);
        };

        try
        {
            Log.Information("Application starting");

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception e)
        {
            Log.Fatal(e, "Application terminated unexpectedly");

            throw;
        }
        finally
        {
            Log.Information("Application shutting down");
            Log.CloseAndFlush();
        }
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}
