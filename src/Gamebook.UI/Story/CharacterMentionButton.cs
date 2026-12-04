using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Gamebook.UI.Story;

internal sealed class CharacterMentionButton : Button
{
    public CharacterMentionButton(string name, Action<string> openCharacter)
    {
        Content = name;
        Padding = new Thickness(0);
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        VerticalContentAlignment = VerticalAlignment.Top;
        ToolTip.SetTip(this, $"Open character: {name}");
        Click += (_, _) => openCharacter(name);
    }

    protected override Type StyleKeyOverride => typeof(Button);

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        if (Presenter?.Child is TextBlock label && label.TextLayout.TextLines.Count > 0)
        {
            // An inline control otherwise aligns its bottom edge to the surrounding baseline.
            TextBlock.SetBaselineOffset(this, label.TextLayout.TextLines[0].Baseline);
        }

        return size;
    }
}
