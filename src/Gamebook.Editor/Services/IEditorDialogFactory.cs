using System.Collections.Immutable;
using Avalonia.Controls;
using Gamebook.Application.Authoring;
using Gamebook.Domain.Ids;
using Gamebook.Editor.Views;
using Gamebook.UI.Dialogs;
using ConfirmationDialog = Gamebook.Editor.Views.ConfirmationDialog;

namespace Gamebook.Editor.Services;

public interface IEditorDialogFactory
{
    T Create<T>()
        where T : Window, new();

    ConfirmationDialog CreateConfirmation(string title, string message, string confirmationText, ConfirmationDefaultAction defaultAction = ConfirmationDefaultAction.Cancel);

    InboundReferencesDialog CreateInboundReferences(EntryId target, ImmutableArray<EntryReference> references);
}
