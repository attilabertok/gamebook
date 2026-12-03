using Avalonia.Controls;
using Avalonia.Data;

namespace Gamebook.Editor.Workspace;

internal sealed class WorkspaceSidebar
{
    private readonly Grid entries;
    private readonly Grid characters;
    private bool sharesMeasuredWidth;

    public WorkspaceSidebar(Window window, Grid entries, Grid characters)
    {
        this.entries = entries;
        this.characters = characters;
        foreach (var (target, source) in characters.ColumnDefinitions.Zip(entries.ColumnDefinitions))
        {
            if (source.Width.IsStar)
            {
                target.Bind(ColumnDefinition.WidthProperty, CompiledBinding.Create(
                    (ColumnDefinition column) => column.Width, source: source, mode: BindingMode.TwoWay));
            }
        }

        window.PropertyChanged += (_, change) =>
        {
            if (change.Property == Window.SizeToContentProperty || change.Property == Window.WindowStateProperty)
            {
                if (!AutoSizesWidth(window))
                {
                    RestoreProportions();
                }
            }
        };
    }

    public void PreserveWidthOnTabChange(Window window, double measuredWidth)
    {
        // Under SizeToContent, each tab measures its star columns against different content.
        // Carry the first sidebar's measured width across tabs while the window sizes to content.
        if (!sharesMeasuredWidth && AutoSizesWidth(window) && measuredWidth > 0)
        {
            sharesMeasuredWidth = true;
            entries.ColumnDefinitions[0].Width = new GridLength(measuredWidth);
        }
    }

    private static bool AutoSizesWidth(Window window) =>
        window.WindowState == WindowState.Normal && window.SizeToContent.HasFlag(SizeToContent.Width);

    private void RestoreProportions()
    {
        if (!sharesMeasuredWidth)
        {
            return;
        }

        var visible = TopLevel.GetTopLevel(entries) is null ? characters : entries;
        var sidebar = entries.ColumnDefinitions[0].Width.Value;
        var detail = visible.ColumnDefinitions[2].ActualWidth;
        if (sidebar > 0 && detail > 0)
        {
            entries.ColumnDefinitions[0].Width = new GridLength(sidebar, GridUnitType.Star);
            entries.ColumnDefinitions[2].Width = new GridLength(detail, GridUnitType.Star);
            sharesMeasuredWidth = false;
        }
    }
}
