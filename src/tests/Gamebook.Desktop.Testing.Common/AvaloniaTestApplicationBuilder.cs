using Avalonia;
using Avalonia.Headless;
using Gamebook.Desktop.Testing.Common.Properties;

namespace Gamebook.Desktop.Testing.Common;

public static class AvaloniaTestApplicationBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<AvaloniaTestApplication>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
