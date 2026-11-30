using Avalonia;
using Gamebook.Infrastructure.Logging;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop;

internal partial class Program
{
    private static AppBuilder ConfigureAvaloniaLogging(AppBuilder builder) => builder.LogToTrace();

    private static void RunWithLogging(string[] args) =>
        ApplicationLogHost.Run(ApplicationKind.Reader, typeof(Program).Assembly.GetName().Version?.ToString() ?? "unknown", host =>
            BuildAvaloniaApp(() => new App(new DesktopComposition(host), host.LoggerFactory.CreateLogger<App>())).StartWithClassicDesktopLifetime(args));
}
