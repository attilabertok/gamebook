using Avalonia;
using Gamebook.Desktop.Startup;

namespace Gamebook.Desktop;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) => App.Run(args);

    // The Avalonia designer discovers this method on the entry point type.
    public static AppBuilder BuildAvaloniaApp() => App.BuildAvaloniaApp(static () => new App());
}
