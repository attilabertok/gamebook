using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Application.Authoring;
using Gamebook.Domain.Ids;

namespace Gamebook.Editor.Views;

public partial class InboundReferencesDialog : Window
{
    public InboundReferencesDialog()
    {
        InitializeComponent();
        DataContext = this;
    }

    public InboundReferencesDialog(
        EntryId targetEntryId,
        ImmutableArray<EntryReference> references)
        : this()
    {
        if (references.IsDefault)
        {
            throw new ArgumentException("References must not be default.", nameof(references));
        }

        TargetEntryId = targetEntryId;
        References = [.. references.Select(static reference => new InboundReferenceViewModel(reference))];
        Message = $"Cannot delete entry {targetEntryId.Format()}.";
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

    internal Task<EntryId?> ShowDialogAsync(Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ct.ThrowIfCancellationRequested();

        return ModalDialogOperation.AwaitResultAsync(
            ShowDialog<EntryId?>(owner),
            () => Dispatcher.UIThread.Post(Close),
            ct);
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
