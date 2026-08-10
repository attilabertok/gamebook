using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;

namespace Gamebook.Editor.Services;

public interface IDialogService
{
    Task ShowErrorAsync(string message, CancellationToken ct);

    Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken ct) =>
        Task.FromResult(false);

    Task<EntryId?> ShowInboundReferencesAsync(
        Window? owner,
        EntryId targetEntryId,
        ImmutableArray<EntryReference> references,
        CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> ShowPreviewAsync(Window? owner, EntryPreview preview, CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> SelectValidationStartEntryAsync(
        Window? owner,
        TargetPickerViewModel picker,
        CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);

    Task<EntryId?> ShowValidationResultsAsync(
        Window? owner,
        ValidationResultsViewModel results,
        CancellationToken ct) =>
        Task.FromResult<EntryId?>(null);
}

public interface IEditorDraftConfirmationService
{
    Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken ct);

    async Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
        Window? owner,
        CancellationToken ct)
    {
        var discard = await ConfirmDiscardDraftAsync(owner, ct);
        return discard ? UnsavedChangesDecision.Discard : UnsavedChangesDecision.Cancel;
    }
}

public enum UnsavedChangesDecision
{
    Save,
    Discard,
    Cancel
}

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
            CanResize = false
        };
        var closeButton = new Button
        {
            Content = "OK",
            IsDefault = true,
            MinWidth = 96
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
                    TextWrapping = TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { closeButton }
                }
            }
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
            DataContext = picker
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
                DataContext = results
            }.ShowDialogAsync(owner, ct);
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
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        var content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 12
        };

        foreach (var paragraph in preview.Paragraphs)
        {
            content.Children.Add(
                new TextBlock
                {
                    Text = paragraph,
                    TextWrapping = TextWrapping.Wrap
                });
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
                IsEnabled = choice.Target is not null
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
            MinWidth = 96
        };
        closeButton.Click += (_, _) => dialog.Close();
        var closePanel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(16),
            Children = { closeButton }
        };
        DockPanel.SetDock(closePanel, Dock.Bottom);
        dialog.Content = new DockPanel
        {
            Children =
            {
                closePanel,
                new ScrollViewer { Content = content }
            }
        };

        return await ModalDialogOperation.AwaitResultAsync(
            dialog.ShowDialog<EntryId?>(owner),
            () => Dispatcher.UIThread.Post(dialog.Close),
            ct);
    }

    private static string FormatEntryId(EntryId id) =>
        $"{id.Act.Value} / {id.Chapter.Value} / {id.Scene.Value} / {id.Code.Value}";
}

internal sealed class EditorDraftConfirmationService : IEditorDraftConfirmationService
{
    public async Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
        Window? owner,
        CancellationToken ct)
    {
        var decision = UnsavedChangesDecision.Cancel;
        var dialog = new Window
        {
            Title = "Unsaved changes",
            Width = 420,
            Height = 180,
            CanResize = false
        };
        var saveButton = new Button
        {
            Content = "Save",
            IsDefault = true,
            MinWidth = 96
        };
        saveButton.Click += (_, _) =>
        {
            decision = UnsavedChangesDecision.Save;
            dialog.Close(true);
        };
        var discardButton = new Button
        {
            Content = "Discard",
            MinWidth = 96
        };
        discardButton.Click += (_, _) =>
        {
            decision = UnsavedChangesDecision.Discard;
            dialog.Close(true);
        };
        var cancelButton = new Button
        {
            Content = "Cancel",
            IsCancel = true,
            MinWidth = 96
        };
        cancelButton.Click += (_, _) => dialog.Close(false);

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 16,
            Children =
            {
                new TextBlock
                {
                    Text = "You have unsaved changes.",
                    TextWrapping = TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancelButton, discardButton, saveButton }
                }
            }
        };

        ct.ThrowIfCancellationRequested();

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            _ = await ModalDialogOperation.AwaitResultAsync(
                dialog.ShowDialog<bool>(owner),
                () => Dispatcher.UIThread.Post(() => dialog.Close(false)),
                ct);
            return decision;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += (_, _) => closed.TrySetResult(true);
        dialog.Show();
        _ = await ModalDialogOperation.AwaitResultAsync(
            closed.Task,
            () => Dispatcher.UIThread.Post(() => dialog.Close(false)),
            ct);
        return decision;
    }

    public async Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken ct)
    {
        var discard = false;
        var dialog = new Window
        {
            Title = "Discard draft",
            Width = 420,
            Height = 180,
            CanResize = false
        };
        var discardButton = new Button
        {
            Content = "Discard",
            IsDefault = true,
            MinWidth = 96
        };
        discardButton.Click += (_, _) =>
        {
            discard = true;
            dialog.Close(true);
        };
        var cancelButton = new Button
        {
            Content = "Cancel",
            IsCancel = true,
            MinWidth = 96
        };
        cancelButton.Click += (_, _) => dialog.Close(false);

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 16,
            Children =
            {
                new TextBlock
                {
                    Text = "Discard unsaved draft changes?",
                    TextWrapping = TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Children = { cancelButton, discardButton }
                }
            }
        };

        ct.ThrowIfCancellationRequested();

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            _ = await ModalDialogOperation.AwaitResultAsync(
                dialog.ShowDialog<bool>(owner),
                () => Dispatcher.UIThread.Post(() => dialog.Close(false)),
                ct);
            return discard;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += (_, _) => closed.TrySetResult(true);
        dialog.Show();
        _ = await ModalDialogOperation.AwaitResultAsync(
            closed.Task,
            () => Dispatcher.UIThread.Post(() => dialog.Close(false)),
            ct);
        return discard;
    }
}
