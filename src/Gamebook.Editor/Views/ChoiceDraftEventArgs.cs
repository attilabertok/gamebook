using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Views;

public sealed class ChoiceDraftEventArgs(ChoiceDraftViewModel choice) : EventArgs
{
    public ChoiceDraftViewModel Choice { get; } =
        choice ?? throw new ArgumentNullException(nameof(choice));
}
