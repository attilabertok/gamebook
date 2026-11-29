namespace Gamebook.Desktop;

public interface IRestartConfirmationService
{
    Task<bool> ConfirmRestartAsync(Window? owner, string message, CancellationToken cancellationToken = default);
}
