using Avalonia.Controls;
using Avalonia.Threading;
using Gamebook.UI.Dialogs;
using ModalDialogOperation = Gamebook.Editor.Dialogs.ModalDialogOperation;

namespace Gamebook.Editor.Drafts;

public sealed class DraftDecisionDialog : Window
{
    private UnsavedChangesDecision decision = UnsavedChangesDecision.Cancel;
    private Button? defaultButton;

    public DraftDecisionDialog()
    {
        SizeToContent = SizeToContent.WidthAndHeight;
    }

    public async Task<UnsavedChangesDecision> ShowAsync(Window? owner, DraftDecisionRequest request, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Title = request.Title;
        var cancel = CreateButton("Cancel", UnsavedChangesDecision.Cancel);
        cancel.IsCancel = true;
        cancel.IsDefault = request.SaveVisibility == SaveVisibility.Hide;
        var discard = CreateButton(request.DiscardText, UnsavedChangesDecision.Discard);
        var save = CreateButton(request.SaveText, UnsavedChangesDecision.Save);
        save.IsDefault = request.SaveVisibility == SaveVisibility.Show;
        save.IsVisible = request.SaveVisibility == SaveVisibility.Show;
        defaultButton = save.IsVisible ? save : cancel;
        Content = DialogLayout.Create(request.Message, save, discard, cancel);

        if (owner is { IsVisible: true })
        {
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            _ = await ModalDialogOperation.AwaitResultAsync(
                ShowDialog<UnsavedChangesDecision>(owner),
                () => Dispatcher.UIThread.Post(Close),
                cancellationToken);
            return decision;
        }

        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Closed += (_, _) => closed.TrySetResult(true);
        Show();
        await ModalDialogOperation.AwaitResultAsync(closed.Task, () => Dispatcher.UIThread.Post(Close), cancellationToken);
        return decision;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        defaultButton?.Focus();
    }

    private Button CreateButton(string text, UnsavedChangesDecision answer)
    {
        var button = new Button { Content = text };
        button.Click += (_, _) =>
        {
            decision = answer;
            Close(answer);
        };
        return button;
    }
}
