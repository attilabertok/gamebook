using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Gamebook.Desktop.ViewModels;
using Gamebook.UI.Story;

namespace Gamebook.Desktop;

public sealed class StoryTextBlock : TextBlock
{
    public static readonly StyledProperty<StoryItemViewModel?> ItemProperty =
        AvaloniaProperty.Register<StoryTextBlock, StoryItemViewModel?>(nameof(Item));

    public StoryTextBlock()
    {
        TextWrapping = TextWrapping.Wrap;
    }

    public StoryItemViewModel? Item
    {
        get => GetValue(ItemProperty);
        set => SetValue(ItemProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TextBlock);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemProperty)
        {
            Rebuild();
        }
    }

    private void Rebuild()
    {
        var inlines = Inlines ??= [];
        inlines.Clear();
        if (Item is { } item)
        {
            StoryParagraphRenderer.Append(
                inlines,
                [.. item.Lines.Select(line => new StoryLinePresentation(line.Speaker, line.Text, line.Color))],
                item.Palette);
        }
    }
}
