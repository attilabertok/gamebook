using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Dialogs;

namespace Gamebook.Editor.Entries;

public partial class InboundReferencesDialog : Window
{
    public InboundReferencesDialog()
    {
        InitializeComponent();
        DataContext = this;
    }

    public InboundReferencesDialog(
        EntryHasInboundReferences blocked)
        : this()
    {
        ArgumentNullException.ThrowIfNull(blocked);
        TargetEntryId = blocked.Id;
        References = [.. blocked.References.Select(static reference => new InboundReferenceViewModel(reference))];
        Message = $"Cannot delete entry {TargetEntryId.Format()}.";
        DataContext = null;
        DataContext = this;
    }

    public EntryId TargetEntryId { get; private set; }

    public string Message { get; private set; } = string.Empty;

    public IReadOnlyList<InboundReferenceViewModel> References { get; private set; } = [];

    internal EntryId? OpenedReferenceId { get; private set; }

    internal void OpenReference(InboundReferenceViewModel reference)
    {
        ArgumentNullException.ThrowIfNull(reference);

        OpenedReferenceId = reference.SourceEntryId;
        Close(reference.SourceEntryId);
    }

    internal Task<EntryId?> ShowDialogAsync(Window owner, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(owner);
        cancellationToken.ThrowIfCancellationRequested();

        return ModalDialogOperation.AwaitResultAsync(
            ShowDialog<EntryId?>(owner),
            () => Dispatcher.UIThread.Post(Close),
            cancellationToken);
    }

    private void OpenReferenceButton_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is InboundReferenceViewModel reference)
        {
            OpenReference(reference);
        }
    }

    private void CloseButton_Click(object? sender, RoutedEventArgs e) => Close();
}
