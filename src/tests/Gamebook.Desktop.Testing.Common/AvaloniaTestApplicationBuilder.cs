using Avalonia;
using Avalonia.Headless;

namespace Gamebook.Desktop.Tests;

public static class AvaloniaTestApplicationBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<AvaloniaTestApplication>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
