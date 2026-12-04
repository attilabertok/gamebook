using Avalonia.Headless.XUnit;
using Avalonia.Themes.Fluent;
using FluentAssertions;
using Gamebook.Desktop.Startup;

namespace Gamebook.Desktop.Tests.Component.Startup;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class AppTests
{
    [AvaloniaFact]
    public void Initialize_loads_the_reader_theme()
    {
        var app = new App();

        app.Initialize();

        app.Styles.Should().ContainSingle(style => style is FluentTheme);
    }
}
