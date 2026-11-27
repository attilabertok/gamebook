using Avalonia.Controls;
using Gamebook.UI;

namespace Gamebook.Desktop.Services;

internal static class ReaderWindowLayout
{
    public static void Configure(Window window)
    {
        WindowSizing.FitMainWindowContentToAvailableScreen(window);
        window.Opened += ApplyInitialSize;
    }

    private static void ApplyInitialSize(object? sender, EventArgs args)
    {
        if (sender is not Window window)
        {
            return;
        }

        window.Opened -= ApplyInitialSize;
        if (window.SizeToContent == SizeToContent.Manual)
        {
            return;
        }

        var screen = window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary;
        window.SizeToContent = SizeToContent.Manual;
        if (screen is not null)
        {
            var available = WindowSizing.AvailableContentSize(screen.WorkingArea, screen.Scaling);
            window.Width = available.Width;
            window.Height = available.Height;
        }
    }
}
