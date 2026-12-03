using Avalonia.Controls;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Editor.Entries;
using Gamebook.UI.Dialogs;

namespace Gamebook.Editor.Dialogs;

public interface IEditorDialogFactory
{
    T Create<T>()
        where T : Window, new();

    ConfirmationDialog CreateConfirmation(ConfirmationRequest request);

    InboundReferencesDialog CreateInboundReferences(EntryHasInboundReferences blocked);
}
