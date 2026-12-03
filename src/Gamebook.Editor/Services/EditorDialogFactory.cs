using Avalonia.Controls;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Editor.Views;
using Gamebook.UI;
using Gamebook.UI.Dialogs;
using ConfirmationDialog = Gamebook.Editor.Views.ConfirmationDialog;

namespace Gamebook.Editor.Services;

public class EditorDialogFactory(IWindowFactory? factory = null) : IEditorDialogFactory
{
    private readonly IWindowFactory factory = factory ?? new WindowFactory();

    public virtual T Create<T>()
        where T : Window, new()
    {
        return factory.Create<T>();
    }

    public virtual ConfirmationDialog CreateConfirmation(ConfirmationRequest request)
    {
        var dialog = new ConfirmationDialog(request);
        WindowSizing.FitToAvailableScreen(dialog);
        return dialog;
    }

    public virtual InboundReferencesDialog CreateInboundReferences(EntryHasInboundReferences blocked)
    {
        var dialog = new InboundReferencesDialog(blocked);
        WindowSizing.FitToAvailableScreen(dialog);
        return dialog;
    }
}
