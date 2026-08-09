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
