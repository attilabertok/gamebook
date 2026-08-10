using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;

[assembly: AvaloniaTestApplication(typeof(Gamebook.Desktop.Tests.AvaloniaTestApplicationBuilder))]

namespace Gamebook.Desktop.Tests;

public sealed class AvaloniaTestApplication : Avalonia.Application;

public static class AvaloniaTestApplicationBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<AvaloniaTestApplication>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}
