using Avalonia;
using Gamebook.Editor.Startup;
using Gamebook.Infrastructure.Logging;
using Microsoft.Extensions.Logging;

namespace Gamebook.Editor;

internal partial class Program
{
    private static AppBuilder ConfigureAvaloniaLogging(AppBuilder builder) => builder.LogToTrace();

    private static void RunWithLogging(string[] args) =>
        ApplicationLogHost.Run(ApplicationKind.Editor, typeof(Program).Assembly.GetName().Version?.ToString() ?? "unknown", host =>
            BuildAvaloniaApp(() => new App(new EditorComposition(host), host.LoggerFactory.CreateLogger<App>())).StartWithClassicDesktopLifetime(args));
}
