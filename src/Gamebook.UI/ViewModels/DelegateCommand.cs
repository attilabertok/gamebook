using System.Windows.Input;

namespace Gamebook.UI.ViewModels;

public sealed class DelegateCommand(Func<Task> executeAsync, Func<bool>? canExecute = null) : ICommand
{
    private readonly Func<Task> executeAsync = executeAsync ?? throw new ArgumentNullException(nameof(executeAsync));

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;

    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        try
        {
            await executeAsync();
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
