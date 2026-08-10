using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor;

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
        References = references.Select(static reference => new InboundReferenceViewModel(reference)).ToArray();
        Message = $"Cannot delete entry {FormatEntryId(targetEntryId)}.";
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

    private static string FormatEntryId(EntryId id) =>
        $"{id.Act.Value} / {id.Chapter.Value} / {id.Scene.Value} / {id.Code.Value}";
}

public sealed record InboundReferenceViewModel(EntryReference Reference)
{
    public EntryId SourceEntryId => Reference.SourceEntryId;

    public string SourceEntryDisplayText =>
        $"{SourceEntryId.Act.Value} / {SourceEntryId.Chapter.Value} / {SourceEntryId.Scene.Value} / {SourceEntryId.Code.Value}";

    public string ChoiceText => Reference.ChoiceText;
}
