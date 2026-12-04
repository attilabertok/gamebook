using System.Windows.Input;
using Gamebook.UI.ViewModels;

namespace Gamebook.Desktop.Navigation;

public sealed class ReaderCommands : IDisposable
{
    private readonly ReaderActions actions;
    private readonly IReadOnlyDictionary<ReaderActionKind, DelegateCommand> commands;

    public ReaderCommands(ReaderActions actions)
    {
        this.actions = actions ?? throw new ArgumentNullException(nameof(actions));
        commands = new Dictionary<ReaderActionKind, DelegateCommand>
        {
            [ReaderActionKind.Back] = Create(ReaderActionKind.Back, () => actions.BackAsync()),
            [ReaderActionKind.Forward] = Create(ReaderActionKind.Forward, () => actions.ForwardAsync()),
            [ReaderActionKind.Restart] = Create(ReaderActionKind.Restart, () => actions.RestartAsync()),
            [ReaderActionKind.OpenBook] = Create(ReaderActionKind.OpenBook, () => actions.OpenBookAsync()),
        };
        actions.AvailabilityChanged += Refresh;
    }

    public ICommand Back => commands[ReaderActionKind.Back];

    public ICommand Forward => commands[ReaderActionKind.Forward];

    public ICommand Restart => commands[ReaderActionKind.Restart];

    public ICommand OpenBook => commands[ReaderActionKind.OpenBook];

    public bool TryExecute(ReaderActionKind kind)
    {
        if (!commands.TryGetValue(kind, out var command) || !command.CanExecute(null))
        {
            return false;
        }

        command.Execute(null);
        return true;
    }

    public void Dispose() => actions.AvailabilityChanged -= Refresh;

    private DelegateCommand Create(ReaderActionKind kind, Func<Task> execute) =>
        new(execute, () => actions.CanExecute(kind));

    private void Refresh()
    {
        foreach (var command in commands.Values)
        {
            command.RaiseCanExecuteChanged();
        }
    }
}
