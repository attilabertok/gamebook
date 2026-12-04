using Avalonia;
using Avalonia.Controls;

namespace Gamebook.UI.Windowing;

public static class WindowSizing
{
    private const double WorkingAreaContentFraction = 0.9;

    public static Size AvailableContentSize(PixelRect workingArea, double scaling) =>
        new(workingArea.Width / scaling * WorkingAreaContentFraction, workingArea.Height / scaling * WorkingAreaContentFraction);

    public static void FitMainWindowContentToAvailableScreen(Window window)
    {
        window.SizeToContent = SizeToContent.WidthAndHeight;
        ApplyContentLimits();
        window.Opened += (_, _) => ApplyContentLimits();
        window.PositionChanged += (_, _) => ApplyContentLimits();
        window.ScalingChanged += (_, _) => ApplyContentLimits();
        window.PropertyChanged += (_, args) =>
        {
            if (args.Property == Window.WindowStateProperty || args.Property == Window.SizeToContentProperty)
            {
                ApplyContentLimits();
            }
        };

        void ApplyContentLimits()
        {
            var screen = window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary;
            if (window.Content is not Control content || screen is null)
            {
                return;
            }

            // Windows consults the normal window's maximum size before it sends the maximize notification.
            // Constrain the content measurement so the native frame can always use the full working area.
            var available = AvailableContentSize(screen.WorkingArea, screen.Scaling);
            var sizing = window.WindowState == WindowState.Normal ? window.SizeToContent : SizeToContent.Manual;
            content.MaxWidth = sizing.HasFlag(SizeToContent.Width)
                ? Math.Max(0, available.Width - content.Margin.Left - content.Margin.Right)
                : double.PositiveInfinity;
            content.MaxHeight = sizing.HasFlag(SizeToContent.Height)
                ? Math.Max(0, available.Height - content.Margin.Top - content.Margin.Bottom)
                : double.PositiveInfinity;
        }
    }

    public static void FitToAvailableScreen(Window window)
    {
        window.SizeToContent = SizeToContent.WidthAndHeight;
        ApplyWorkingArea(window);
        window.Opened += (_, _) => ApplyWorkingArea(window);
        window.PositionChanged += (_, _) => ApplyWorkingArea(window);
    }

    private static void ApplyWorkingArea(Window window)
    {
        var screen = window.Screens.ScreenFromWindow(window) ?? window.Screens.Primary;
        if (screen is null)
        {
            return;
        }

        var available = AvailableContentSize(screen.WorkingArea, screen.Scaling);
        window.MaxWidth = available.Width;
        window.MaxHeight = available.Height;
    }
}
