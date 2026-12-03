using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;

namespace Gamebook.Editor.Validation;

public sealed class ValidationScopeDialog : Window
{
    private readonly TextBlock prompt = new() { TextWrapping = Avalonia.Media.TextWrapping.Wrap };
    private readonly Button savedVersion;
    private readonly Button save;

    public ValidationScopeDialog()
    {
        Title = "Validate saved content";
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var cancel = CreateButton("Cancel", SavedContentDecision.Cancel);
        cancel.IsCancel = true;
        save = CreateButton("Save and validate", SavedContentDecision.SaveAndContinue);
        savedVersion = CreateButton("Validate saved version", SavedContentDecision.UseSavedVersion);
        save.IsDefault = true;
        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 16,
            Children =
            {
                prompt,
                new WrapPanel
                {
                    Orientation = Orientation.Horizontal,
                    ItemSpacing = 8,
                    LineSpacing = 8,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { save, savedVersion, cancel },
                },
            },
        };
        SetAction("Validate");
    }

    public void SetAction(string action)
    {
        Title = $"{action} saved content";
        prompt.Text = $"This entry has unsaved changes. {action} uses saved content.";
        save.Content = $"Save and {action.ToLowerInvariant()}";
        savedVersion.Content = $"{action} saved version";
    }

    public Task<SavedContentDecision> ShowAsync(Window owner, CancellationToken cancellationToken = default) =>
        ModalDialogOperation.AwaitResultAsync(
            ShowDialog<SavedContentDecision>(owner),
            () => Dispatcher.UIThread.Post(Close),
            cancellationToken);

    private Button CreateButton(string text, SavedContentDecision decision)
    {
        var button = new Button { Content = text, Margin = new Thickness(4) };
        button.Click += (_, _) => Close(decision);
        return button;
    }
}
