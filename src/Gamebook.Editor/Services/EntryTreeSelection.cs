using Avalonia.Controls;
using Avalonia.Threading;
using Gamebook.Domain.Entries;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Services;

internal sealed class EntryTreeSelection(TreeView tree)
{
    private TreeSelectionUpdate update;

    public bool IsSynchronizing => update == TreeSelectionUpdate.Synchronize;

    public EntryTreeNodeViewModel? Current { get; private set; }

    public void Accept(EntryTreeNodeViewModel node) => Current = node;

    public void Synchronize(IReadOnlyList<EntryTreeNodeViewModel> nodes, EntryId? selectedId)
    {
        Select(selectedId is { } id ? FindEntryTreeNode(nodes, id) : null);
        if (selectedId is { } entryId)
        {
            Dispatcher.UIThread.Post(() => RevealEntry(tree, nodes, entryId), DispatcherPriority.Loaded);
        }
    }

    public void Select(EntryTreeNodeViewModel? node)
    {
        update = TreeSelectionUpdate.Synchronize;
        try
        {
            Current = node;
            tree.SelectedItem = node;
        }
        finally
        {
            update = TreeSelectionUpdate.Navigate;
        }
    }

    private static EntryTreeNodeViewModel? FindEntryTreeNode(
        IEnumerable<EntryTreeNodeViewModel> nodes,
        EntryId id)
    {
        foreach (var node in nodes)
        {
            if (node.EntryId == id)
            {
                return node;
            }

            var descendant = FindEntryTreeNode(node.Children, id);
            if (descendant is not null)
            {
                return descendant;
            }
        }

        return null;
    }

    private static void RevealEntry(ItemsControl parent, IReadOnlyList<EntryTreeNodeViewModel> nodes, EntryId id)
    {
        var ancestor = nodes.FirstOrDefault(node => FindEntryTreeNode([node], id) is not null);
        if (ancestor is null || parent.ContainerFromItem(ancestor) is not TreeViewItem container)
        {
            return;
        }

        if (ancestor.EntryId == id)
        {
            container.BringIntoView();
            return;
        }

        container.IsExpanded = true;
        container.UpdateLayout();
        RevealEntry(container, ancestor.Children, id);
    }
}
