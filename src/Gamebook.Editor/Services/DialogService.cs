using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;

namespace Gamebook.Editor.Services;

public interface IDialogService
{
    Task ShowErrorAsync(string message, CancellationToken ct);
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
        using var registration = ct.Register(dialog.Close);
        ct.ThrowIfCancellationRequested();

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ct.ThrowIfCancellationRequested();
            await dialog.ShowDialog(owner);
            return;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += (_, _) => closed.TrySetResult();
        ct.ThrowIfCancellationRequested();
        dialog.Show();
        await closed.Task.WaitAsync(ct);
    }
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

        using var registration = ct.Register(() => dialog.Close(false));
        ct.ThrowIfCancellationRequested();

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            _ = await dialog.ShowDialog<bool>(owner).WaitAsync(ct);
            return decision;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += (_, _) => closed.TrySetResult();
        dialog.Show();
        await closed.Task.WaitAsync(ct);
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

        using var registration = ct.Register(() => dialog.Close(false));
        ct.ThrowIfCancellationRequested();

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            _ = await dialog.ShowDialog<bool>(owner).WaitAsync(ct);
            return discard;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        dialog.Closed += (_, _) => closed.TrySetResult();
        dialog.Show();
        await closed.Task.WaitAsync(ct);
        return discard;
    }
}
