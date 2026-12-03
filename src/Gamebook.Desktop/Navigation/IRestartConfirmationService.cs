namespace Gamebook.Desktop.Navigation;

public interface IRestartConfirmationService
{
    Task<bool> ConfirmRestartAsync(Window? owner, string message, CancellationToken cancellationToken = default);
}
