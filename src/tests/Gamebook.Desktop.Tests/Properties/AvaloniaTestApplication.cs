using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(Gamebook.Desktop.Tests.AvaloniaTestApplicationBuilder))]

namespace Gamebook.Desktop.Tests;

public sealed class AvaloniaTestApplication : Avalonia.Application;
