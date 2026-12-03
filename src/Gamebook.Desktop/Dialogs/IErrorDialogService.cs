namespace Gamebook.Desktop.Dialogs;

public interface IErrorDialogService
{
    Task ShowErrorAsync(string message, CancellationToken cancellationToken = default);
}
