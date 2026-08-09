using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Gamebook.Desktop;

public interface IErrorDialogService
{
    Task ShowErrorAsync(string message, CancellationToken ct);
}

public sealed class UiOperationGuard(IErrorDialogService errorDialogService)
{
    private readonly IErrorDialogService _errorDialogService = errorDialogService ?? throw new ArgumentNullException(nameof(errorDialogService));

    public async Task<bool> RunAsync(
        Func<CancellationToken, Task> operation,
        Func<CancellationToken, Task>? onFailure = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);

        try
        {
            await operation(cancellationToken);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception exception)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            try
            {
                await _errorDialogService.ShowErrorAsync(exception.GetBaseException().Message, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }

            if (onFailure is not null)
            {
                try
                {
                    await onFailure(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    return false;
                }
            }

            return false;
        }
    }
}

internal sealed class ErrorDialogService : IErrorDialogService
{
    public async Task ShowErrorAsync(string message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var owner = (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.MainWindow;
        var dialog = new Window
        {
            Title = "Reader error",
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
                    Children =
                    {
                        closeButton
                    }
                }
            }
        };

        await DialogWindowHost.ShowMessageAsync(dialog, owner, ct);
    }
}
