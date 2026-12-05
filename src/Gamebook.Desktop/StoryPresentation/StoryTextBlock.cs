using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Media;
using Gamebook.Domain.Characters;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.StoryPresentation;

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

    protected override AutomationPeer OnCreateAutomationPeer() => new StoryTextBlockAutomationPeer(this);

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
                item.Palette,
                syntax: item.Syntax);

            var paragraphText = string.Join("\n", item.Lines.Select(line => line.Text));
            var targets = CharacterMentionParser.Find(paragraphText, item.Syntax)
                .Where(mention => mention.Alias is not null && item.Palette.Resolve(mention.Name) is not null)
                .Select(mention => mention.Name);
            var accessibleName = string.Join(" ", new[] { inlines.Text }.Concat(targets));
            AutomationProperties.SetName(this, accessibleName);
        }
    }

    private sealed class StoryTextBlockAutomationPeer(StoryTextBlock owner) : TextBlockAutomationPeer(owner)
    {
        protected override string? GetNameCore() =>
            AutomationProperties.GetName(Owner) is { Length: > 0 } name ? name : base.GetNameCore();
    }
}
