using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Preview;
using Gamebook.UI.Icons;
using Gamebook.UI.Story;
using ModalDialogOperation = Gamebook.Editor.Dialogs.ModalDialogOperation;

namespace Gamebook.Editor.Playtesting;

public sealed class PlaytestDialog : Window
{
    private readonly StackPanel story = new() { Spacing = 8 };
    private readonly StackPanel choices = new() { Spacing = 8 };
    private readonly TextBlock location = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock error = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.IndianRed };
    private readonly Button back = CreateNavigationButton(IconSymbol.Back, "Back");
    private readonly Button forward = CreateNavigationButton(IconSymbol.Forward, "Forward");
    private PlaytestViewModel? model;
    private CancellationToken operationToken;

    public PlaytestDialog()
    {
        Title = "Playtest — saved content snapshot";
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var restart = new Button { Content = "Restart playtest" };
        var edit = new Button { Content = "Edit this entry" };
        var close = new Button { Content = "Close", IsCancel = true };
        back.Click += async (_, _) => await RunAsync(ct => model!.GoBackAsync(ct));
        forward.Click += async (_, _) => await RunAsync(ct => model!.GoForwardAsync(ct));
        restart.Click += async (_, _) => await RunAsync(ct => model!.RestartAsync(ct));
        edit.Click += (_, _) => Close(model?.CurrentEntryId is { } id ? new EditorNavigationIntentBase.EditEntry(id) : null);
        close.Click += (_, _) => Close();
        var history = new WrapPanel { ItemSpacing = 8, Children = { back, forward } };
        var toolbar = new WrapPanel { ItemSpacing = 16, LineSpacing = 8, Children = { history, restart } };
        var header = new StackPanel
        {
            Spacing = 8,
            Children = { toolbar },
        };
        var body = new ScrollViewer
        {
            Content = new StackPanel
            {
                Spacing = 16,
                Children =
                {
                    new TextBlock { Text = "Saved content snapshot — changes in the editor are not included", TextWrapping = TextWrapping.Wrap },
                    location,
                    error,
                    story,
                    choices,
                },
            },
        };
        var footer = new WrapPanel
        {
            Name = "PlaytestFooter",
            HorizontalAlignment = HorizontalAlignment.Right,
            ItemSpacing = 8,
            LineSpacing = 8,
            Children = { edit, close },
        };
        Grid.SetRow(body, 1);
        Grid.SetRow(footer, 2);
        Content = new Grid
        {
            Margin = new Thickness(16),
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            RowSpacing = 16,
            Children = { header, body, footer },
        };
    }

    public async Task<EntryId?> ShowAsync(Window owner, PlaytestViewModel viewModel, CancellationToken cancellationToken = default) =>
        (await ShowNavigationAsync(owner, viewModel, cancellationToken)).Match(
            intent => intent is EditorNavigationIntentBase.EditEntry edit ? (EntryId?)edit.Target : null,
            () => null);

    public async Task<Domain.Foundation.Option<EditorNavigationIntentBase>> ShowNavigationAsync(Window owner, PlaytestViewModel viewModel, CancellationToken cancellationToken = default)
    {
        model = viewModel;
        operationToken = cancellationToken;
        Render();
        var intent = await ModalDialogOperation.AwaitResultAsync(ShowDialog<EditorNavigationIntentBase?>(owner), () => Dispatcher.UIThread.Post(Close), cancellationToken);
        return intent is { } navigation
            ? Domain.Foundation.Option<EditorNavigationIntentBase>.Some(navigation)
            : Domain.Foundation.Option<EditorNavigationIntentBase>.None();
    }

    private static Button CreateNavigationButton(IconSymbol symbol, string name)
    {
        var button = new Button { Content = new SymbolIcon { Symbol = symbol } };
        Avalonia.Automation.AutomationProperties.SetName(button, name);
        ToolTip.SetTip(button, name);
        return button;
    }

    private async Task RunAsync(Func<CancellationToken, Task<bool>> action)
    {
        try
        {
            await action(operationToken);
            Render();
        }
        catch (OperationCanceledException) when (operationToken.IsCancellationRequested)
        {
        }
    }

    private void Render()
    {
        if (model is null)
        {
            return;
        }

        location.Text = model.CurrentLocation;
        error.Text = model.ErrorMessage;
        back.IsEnabled = model.CanGoBack;
        forward.IsEnabled = model.CanGoForward;
        story.Children.Clear();
        var paragraphs = model.Story;
        var sourceTexts = model.StorySourceTexts;
        for (var index = 0; index < paragraphs.Length; index++)
        {
            story.Children.Add(PreviewParagraphRenderer.Create(
                paragraphs[index],
                model.Palette,
                name => Close(new EditorNavigationIntentBase.OpenCharacter(name)),
                model.Syntax,
                index < sourceTexts.Length ? sourceTexts[index] : null));
        }

        choices.Children.Clear();
        foreach (var choice in model.Choices)
        {
            var button = new ChoiceButton
            {
                ChoiceText = choice.Text,
                Palette = model.Palette,
                Syntax = model.Syntax,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            button.Click += async (_, _) =>
            {
                if (choice.Target is { } target)
                {
                    await RunAsync(ct => model.FollowAsync(target, ct));
                }
            };
            choices.Children.Add(button);
        }
    }
}
