using Avalonia;
using Gamebook.Infrastructure.Logging;

namespace Gamebook.Desktop;

internal partial class Program
{
    private static AppBuilder ConfigureAvaloniaLogging(AppBuilder builder) => builder.LogToTrace();

    private static void RunWithLogging(Action run) =>
        ApplicationLogHost.Run(ApplicationKind.Reader, typeof(Program).Assembly.GetName().Version?.ToString() ?? "unknown", run);
}
