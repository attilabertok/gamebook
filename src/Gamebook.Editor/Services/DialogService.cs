using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;

namespace Gamebook.Editor.Services;

public sealed class DialogService : IDialogService
{
    public async Task ShowErrorAsync(string message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);
        ct.ThrowIfCancellationRequested();

        var dialog = new Window
        {
            Title = "Editor error",
            Width = 420,
            Height = 180,
            CanResize = false,
        };
        var closeButton = new Button
        {
            Content = "OK",
            IsDefault = true,
            MinWidth = 96,
        };
        closeButton.Click += (_, _) => dialog.Close();

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 16,
            Children =
            {
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { closeButton },
                },
            },
        };

        var owner = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        ct.ThrowIfCancellationRequested();

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ct.ThrowIfCancellationRequested();
            _ = await ModalDialogOperation.AwaitResultAsync(
                dialog.ShowDialog<object?>(owner),
                () => Dispatcher.UIThread.Post(dialog.Close),
                ct);
            return;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += (_, _) => closed.TrySetResult(true);
        ct.ThrowIfCancellationRequested();
        dialog.Show();
        _ = await ModalDialogOperation.AwaitResultAsync(
            closed.Task,
            () => Dispatcher.UIThread.Post(dialog.Close),
            ct);
    }

    public Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken ct)
    {
        if (owner is null || !owner.IsVisible)
        {
            return Task.FromResult(false);
        }

        var dialog = new ConfirmationDialog(
            "Delete entry",
            $"Delete entry {FormatEntryId(entryId)}? This cannot be undone.",
            "Delete");
        return dialog.ShowDialogAsync(owner, ct);
    }

    public Task<bool> ConfirmRenameCharacterAsync(
        CharacterName from,
        CharacterName to,
        int lineCount,
        CancellationToken ct) =>
        ConfirmOnMainWindowAsync(
            "Rename character",
            $"Rename '{from.Value}' to '{to.Value}'? {FormatLineCount(lineCount)} will be updated.",
            "Rename",
            ct);

    public Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, int lineCount, CancellationToken ct) =>
        ConfirmOnMainWindowAsync(
            "Delete character",
            $"Delete '{name.Value}'? {FormatLineCount(lineCount)} use this character and will no longer be coloured. This cannot be undone.",
            "Delete",
            ct);

    public Task<EntryId?> ShowInboundReferencesAsync(
        Window? owner,
        EntryId targetEntryId,
        ImmutableArray<EntryReference> references,
        CancellationToken ct)
    {
        if (owner is null || !owner.IsVisible)
        {
            return Task.FromResult<EntryId?>(null);
        }

        return new InboundReferencesDialog(targetEntryId, references).ShowDialogAsync(owner, ct);
    }

    public Task<EntryId?> ShowPreviewAsync(Window? owner, EntryPreview preview, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(preview);

        return owner is null || !owner.IsVisible
            ? Task.FromResult<EntryId?>(null)
            : ShowPreviewDialogAsync(owner, preview, ct);
    }

    public async Task<EntryId?> SelectValidationStartEntryAsync(
        Window? owner,
        TargetPickerViewModel picker,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(picker);

        if (owner is null || !owner.IsVisible)
        {
            return null;
        }

        var selection = await new TargetPickerDialog
        {
            Title = "Select validation start entry",
            DataContext = picker,
        }.ShowDialogAsync(owner, ct);
        return selection?.EntryId;
    }

    public Task<EntryId?> ShowValidationResultsAsync(
        Window? owner,
        ValidationResultsViewModel results,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(results);

        return owner is null || !owner.IsVisible
            ? Task.FromResult<EntryId?>(null)
            : new ValidationResultsView
            {
                DataContext = results,
            }.ShowDialogAsync(owner, ct);
    }

    internal static TextBlock CreateParagraphBlock(ImmutableArray<PreviewLine> lines)
    {
        var block = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var inlines = block.Inlines ??= [];

        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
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

        return block;
    }

    private static async Task<EntryId?> ShowPreviewDialogAsync(
        Window owner,
        EntryPreview preview,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        var dialog = new Window
        {
            Title = "Preview",
            Width = 640,
            Height = 560,
            MinWidth = 420,
            MinHeight = 300,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        var content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12,
        };

        foreach (var paragraph in GetParagraphLines(preview))
        {
            content.Children.Add(CreateParagraphBlock(paragraph));
        }

        if (!preview.Choices.IsEmpty)
        {
            content.Children.Add(new TextBlock { Text = "Choices", FontWeight = FontWeight.SemiBold });
        }

        foreach (var choice in preview.Choices)
        {
            var button = new Button
            {
                Content = choice.Text,
                HorizontalAlignment = HorizontalAlignment.Left,
                IsEnabled = choice.Target is not null,
            };
            button.Click += (_, _) =>
            {
                if (choice.Target is EntryId target)
                {
                    dialog.Close(target);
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

        return await ModalDialogOperation.AwaitResultAsync(
            dialog.ShowDialog<EntryId?>(owner),
            () => Dispatcher.UIThread.Post(dialog.Close),
            ct);
    }

    private static IEnumerable<ImmutableArray<PreviewLine>> GetParagraphLines(EntryPreview preview) =>
        preview.Lines.Length == preview.Paragraphs.Length
            ? preview.Lines
            : preview.Paragraphs.Select(paragraph => ImmutableArray.Create(new PreviewLine(null, paragraph, null)));

    private static Task<bool> ConfirmOnMainWindowAsync(
        string title,
        string message,
        string confirmationText,
        CancellationToken ct)
    {
        var owner = (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        return owner is null || !owner.IsVisible
            ? Task.FromResult(false)
            : new ConfirmationDialog(title, message, confirmationText).ShowDialogAsync(owner, ct);
    }

    private static string FormatLineCount(int lineCount) =>
        lineCount == 1 ? "1 line" : $"{lineCount} lines";

    private static string FormatEntryId(EntryId id) =>
        $"{id.Act.Value} / {id.Chapter.Value} / {id.Scene.Value} / {id.Code.Value}";
}
