using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.UI.Story;
using ModalDialogOperation = Gamebook.Editor.Dialogs.ModalDialogOperation;

namespace Gamebook.Editor.Preview;

public sealed class EntryPreviewDialog : Window
{
    public async Task<Domain.Foundation.Option<EditorNavigationIntentBase>> ShowNavigationAsync(
        Window owner,
        EntryPreview preview,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var dialog = this;
        dialog.Title = "Draft preview — current entry";
        dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
        };

        content.Children.Add(new TextBlock { Text = "Current draft, including unsaved changes. Use Edit target to leave the preview and edit another entry.", TextWrapping = TextWrapping.Wrap });

        var paragraphs = GetParagraphLines(preview).ToArray();
        for (var index = 0; index < paragraphs.Length; index++)
        {
            content.Children.Add(PreviewParagraphRenderer.Create(
                paragraphs[index],
                preview.Palette,
                name => dialog.Close(new EditorNavigationIntentBase.OpenCharacter(name)),
                preview.Syntax,
                index < preview.Paragraphs.Length ? preview.Paragraphs[index] : null));
        }

        if (!preview.Choices.IsEmpty)
        {
            content.Children.Add(new TextBlock { Text = "Choices", FontWeight = FontWeight.SemiBold });
        }

        foreach (var choice in preview.Choices)
        {
            var button = new ChoiceButton
            {
                ChoiceText = $"Edit target: {choice.Text}",
                Palette = preview.Palette,
                Syntax = preview.Syntax,
                HorizontalAlignment = HorizontalAlignment.Left,
                IsEnabled = choice.Target is not null,
            };
            button.Click += (_, _) =>
            {
                if (choice.Target is EntryId target)
                {
                    dialog.Close(new EditorNavigationIntentBase.EditEntry(target));
                }
            };
            content.Children.Add(button);
        }

        var closeButton = new Button
        {
            Content = "Close",
            IsCancel = true,
            IsDefault = preview.Choices.IsEmpty,
            MinWidth = 96,
        };
        closeButton.Click += (_, _) => dialog.Close();
        var closePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16),
            Children = { closeButton },
        };
        DockPanel.SetDock(closePanel, Dock.Bottom);
        dialog.Content = new DockPanel
        {
            Children =
            {
                closePanel,
                new ScrollViewer { Content = content },
            },
        };

        var intent = await ModalDialogOperation.AwaitResultAsync(
            dialog.ShowDialog<EditorNavigationIntentBase?>(owner),
            () => Dispatcher.UIThread.Post(dialog.Close),
            cancellationToken);
        return intent is { } navigation
            ? Domain.Foundation.Option<EditorNavigationIntentBase>.Some(navigation)
            : Domain.Foundation.Option<EditorNavigationIntentBase>.None();
    }

    private static IEnumerable<ImmutableArray<PreviewLine>> GetParagraphLines(EntryPreview preview) =>
        preview.Lines.Length == preview.Paragraphs.Length
            ? preview.Lines
            : preview.Paragraphs.Select(paragraph => ImmutableArray.Create(new PreviewLine(null, paragraph, null)));
}
