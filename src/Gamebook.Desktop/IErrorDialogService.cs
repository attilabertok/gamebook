namespace Gamebook.Desktop;

public interface IErrorDialogService
{
    Task ShowErrorAsync(string message, CancellationToken ct);
}
