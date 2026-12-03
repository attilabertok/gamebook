using AutoFixture;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using FluentAssertions;
using Gamebook.Desktop.Navigation;
using Gamebook.Editor.Services;
using Gamebook.Editor.Views;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;
using ConfirmationDialog = Gamebook.UI.Dialogs.ConfirmationDialog;

namespace Gamebook.Desktop.Tests.Component;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ButtonSafetyTests
{
    [AvaloniaTheory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Escape)]
    public async Task Destructive_confirmation_defaults_to_cancel_and_places_it_last(Key key)
    {
        var fixture = new GamebookFixture();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var dialog = new WindowFactory().Create<ConfirmationDialog>();
        var request = fixture.Create<ConfirmationRequest>() with { DefaultAction = ConfirmationDefaultAction.Cancel };
        dialog.Configure(request);
        var operation = new DialogHost().ShowConfirmationAsync(dialog, null, TestContext.Current.CancellationToken);
        try
        {
            Press(dialog, key);
            (await operation).Should().Be(ConfirmationResult.Cancelled);
            dialog.GetLogicalDescendants().OfType<Button>().Select(button => button.Content)
                .Should().Equal(request.ConfirmText, request.CancelText);
        }
        finally
        {
            dialog.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Escape)]
    public async Task Discard_only_prompt_defaults_to_cancel(Key key)
    {
        var fixture = new GamebookFixture();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var dialog = new WindowFactory().Create<DraftDecisionDialog>();
        var request = fixture.Create<DraftDecisionRequest>() with { SaveVisibility = SaveVisibility.Hide };
        var operation = dialog.ShowAsync(null, request, TestContext.Current.CancellationToken);
        try
        {
            Press(dialog, key);
            (await operation).Should().Be(UnsavedChangesDecision.Cancel);
            dialog.GetLogicalDescendants().OfType<Button>().Where(button => button.IsVisible).Select(button => button.Content)
                .Should().Equal(request.DiscardText, "Cancel");
        }
        finally
        {
            dialog.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Save_prompt_keeps_save_as_default_and_orders_save_discard_cancel()
    {
        var fixture = new GamebookFixture();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var dialog = new WindowFactory().Create<DraftDecisionDialog>();
        var request = fixture.Create<DraftDecisionRequest>() with { SaveVisibility = SaveVisibility.Show };
        var operation = dialog.ShowAsync(null, request, TestContext.Current.CancellationToken);
        try
        {
            dialog.GetLogicalDescendants().OfType<Button>().Select(button => button.Content)
                .Should().Equal(request.SaveText, request.DiscardText, "Cancel");
            Press(dialog, Key.Enter);
            (await operation).Should().Be(UnsavedChangesDecision.Save);
        }
        finally
        {
            dialog.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(SaveVisibility.Show)]
    [InlineData(SaveVisibility.Hide)]
    public async Task Closing_a_draft_prompt_preserves_the_draft(SaveVisibility saveVisibility)
    {
        var fixture = new GamebookFixture();
        var dialog = new WindowFactory().Create<DraftDecisionDialog>();
        var request = fixture.Create<DraftDecisionRequest>() with { SaveVisibility = saveVisibility };
        var operation = dialog.ShowAsync(null, request, TestContext.Current.CancellationToken);

        dialog.Close();

        (await operation).Should().Be(UnsavedChangesDecision.Cancel);
    }

    [AvaloniaFact]
    public async Task Discard_remains_available_only_through_deliberate_activation()
    {
        var fixture = new GamebookFixture();
        var dialog = new WindowFactory().Create<DraftDecisionDialog>();
        var request = fixture.Create<DraftDecisionRequest>() with { SaveVisibility = SaveVisibility.Hide };
        var operation = dialog.ShowAsync(null, request, TestContext.Current.CancellationToken);

        dialog.GetLogicalDescendants().OfType<Button>().Single(button => Equals(button.Content, request.DiscardText))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        (await operation).Should().Be(UnsavedChangesDecision.Discard);
    }

    [AvaloniaFact]
    public async Task Reader_restart_policy_defaults_to_cancel()
    {
        var fixture = new GamebookFixture();
        fixture.Inject<IWindowFactory>(new WindowFactory());
        fixture.Inject<IDialogHost>(new DialogHost());
        var service = fixture.Create<RestartConfirmationService>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var owner = new Window();
        owner.Show();
        var operation = service.ConfirmRestartAsync(owner, fixture.Data.Lorem.Sentence(), TestContext.Current.CancellationToken);
        try
        {
            var dialog = owner.OwnedWindows.OfType<ConfirmationDialog>().Single();
            Press(dialog, Key.Enter);
            (await operation).Should().BeFalse();
        }
        finally
        {
            foreach (var dialog in owner.OwnedWindows.ToArray())
            {
                dialog.Close();
            }

            owner.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    private static void Press(Window window, Key key)
    {
        var physical = key == Key.Enter ? PhysicalKey.Enter : PhysicalKey.Escape;
        window.KeyPress(key, RawInputModifiers.None, physical, null);
    }
}
