using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Gamebook.Desktop.ViewModels;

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

        if (Item is null)
        {
            return;
        }

        for (var index = 0; index < Item.Lines.Length; index++)
        {
            var line = Item.Lines[index];
            if (index > 0)
            {
                inlines.Add(new LineBreak());
            }

            if (line.Speaker is not null)
            {
                var speaker = new Run($"[{line.Speaker}]: ");
                if (line.Color is { } color)
                {
                    speaker.Foreground = new SolidColorBrush(Color.FromRgb(color.R, color.G, color.B));
                }

                inlines.Add(speaker);
            }

            inlines.Add(new Run(line.Text));
        }
    }
}
