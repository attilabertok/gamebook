using System.Collections.Immutable;
using Avalonia.Controls;
using Gamebook.Application.Authoring;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Views;
using Gamebook.UI;
using Gamebook.UI.Dialogs;
using ConfirmationDialog = Gamebook.Editor.Views.ConfirmationDialog;

namespace Gamebook.Editor.Services;

public class EditorDialogFactory(Gamebook.UI.Dialogs.IWindowFactory? factory = null) : IEditorDialogFactory
{
    private readonly Gamebook.UI.Dialogs.IWindowFactory factory = factory ?? new Gamebook.UI.Dialogs.WindowFactory();

    public virtual T Create<T>()
        where T : Window, new()
    {
        return factory.Create<T>();
    }

    public virtual ConfirmationDialog CreateConfirmation(string title, string message, string confirmationText, ConfirmationDefaultAction defaultAction = ConfirmationDefaultAction.Cancel)
    {
        var dialog = new ConfirmationDialog(title, message, confirmationText, defaultAction);
        WindowSizing.FitToAvailableScreen(dialog);
        return dialog;
    }

    public virtual InboundReferencesDialog CreateInboundReferences(EntryId target, ImmutableArray<EntryReference> references)
    {
        var dialog = new InboundReferencesDialog(target, references);
        WindowSizing.FitToAvailableScreen(dialog);
        return dialog;
    }
}
