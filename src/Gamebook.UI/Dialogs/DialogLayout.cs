using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Gamebook.UI.Dialogs;

public static class DialogLayout
{
    private const double ContentSpacing = 16;
    private const double ButtonSpacing = 8;

    public static Control Create(string message, params Button[] buttons)
    {
        var actions = new WrapPanel
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            ItemSpacing = ButtonSpacing,
            LineSpacing = ButtonSpacing,
        };
        foreach (var button in buttons)
        {
            actions.Children.Add(button);
        }

        Grid.SetRow(actions, 1);
        return new Grid
        {
            Margin = new Thickness(ContentSpacing),
            RowDefinitions = new RowDefinitions("*,Auto"),
            RowSpacing = ContentSpacing,
            Children =
            {
                new ScrollViewer
                {
                    HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                    Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                },
                actions,
            },
        };
    }
}
