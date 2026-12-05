using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Gamebook.UI.Story;

internal sealed class CharacterMentionButton : Button
{
    public CharacterMentionButton(string displayText, string targetName, Action<string> openCharacter)
    {
        Content = displayText;
        Padding = new Thickness(0);
        BorderThickness = new Thickness(0);
        Background = Brushes.Transparent;
        VerticalContentAlignment = VerticalAlignment.Top;
        AutomationProperties.SetName(this, targetName);
        ToolTip.SetTip(this, $"Open character: {targetName}");
        Click += (_, _) => openCharacter(targetName);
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
