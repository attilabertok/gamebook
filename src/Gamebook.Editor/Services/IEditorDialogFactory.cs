using Avalonia.Controls;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Editor.Views;
using Gamebook.UI.Dialogs;
using ConfirmationDialog = Gamebook.Editor.Views.ConfirmationDialog;

namespace Gamebook.Editor.Services;

public interface IEditorDialogFactory
{
    T Create<T>()
        where T : Window, new();

    ConfirmationDialog CreateConfirmation(ConfirmationRequest request);

    InboundReferencesDialog CreateInboundReferences(EntryHasInboundReferences blocked);
}
