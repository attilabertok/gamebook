using Avalonia;
using Gamebook.Editor.Startup;

namespace Gamebook.Editor;

internal partial class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args) => RunWithLogging(args);

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp() => BuildAvaloniaApp(static () => new App());

    private static AppBuilder BuildAvaloniaApp(Func<App> createApp)
        => ConfigureAvaloniaLogging(AppBuilder.Configure(createApp)
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont());
}
