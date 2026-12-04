using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Gamebook.UI.BookSelection;

public sealed class RecentBooksMenuItem : MenuItem
{
    public RecentBooksMenuItem() => ItemsSource = new[] { CreateEmptyItem() };

    public Func<IReadOnlyList<string>>? LoadBooks { get; set; }

    public Func<string, Task>? OpenBookAsync { get; set; }

    protected override Type StyleKeyOverride => typeof(MenuItem);

    protected override void OnSubmenuOpened(RoutedEventArgs e)
    {
        base.OnSubmenuOpened(e);
        if (!ReferenceEquals(e.Source, this) || LoadBooks is null)
        {
            return;
        }

        var paths = LoadBooks();
        var items = paths.Select(CreateBookItem).ToArray();
        ItemsSource = items.Length == 0 ? new[] { CreateEmptyItem() } : items;
    }

    private static MenuItem CreateEmptyItem() => new() { Header = "No recent books", IsEnabled = false };

    private MenuItem CreateBookItem(string path)
    {
        var fileName = Path.GetFileName(path);
        var item = new MenuItem
        {
            Header = new TextBlock
            {
                Text = $"{fileName} — {Path.GetDirectoryName(path)}",
                TextTrimming = TextTrimming.CharacterEllipsis,
            },
        };
        AutomationProperties.SetName(item, $"{fileName}, {path}");
        ToolTip.SetTip(item, path);
        item.Click += async (_, _) =>
        {
            if (OpenBookAsync is { } open)
            {
                await open(path);
            }
        };
        return item;
    }
}
