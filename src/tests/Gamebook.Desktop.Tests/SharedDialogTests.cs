using AutoFixture;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using GameBook.Testing.Common;
using Gamebook.UI.Dialogs;

namespace Gamebook.Desktop.Tests;

[Collection(nameof(AvaloniaTestCollection))]
[Trait("Category", "Component")]
public sealed class SharedDialogTests
{
    [AvaloniaTheory]
    [InlineData(Key.Escape, ConfirmationResult.Cancelled)]
    [InlineData(Key.Enter, ConfirmationResult.Confirmed)]
    public async Task Hidden_owner_uses_modeless_fallback_and_standard_dialog_keys(Key key, ConfirmationResult expected)
    {
        var fixture = new GamebookFixture();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var owner = new Window();
        var dialog = new WindowFactory().Create<ConfirmationDialog>();
        dialog.Configure(fixture.Create<ConfirmationRequest>() with { DefaultAction = ConfirmationDefaultAction.Confirm });
        try
        {
            var operation = new DialogHost().ShowConfirmationAsync(dialog, owner, TestContext.Current.CancellationToken);
            var physicalKey = key == Key.Escape ? PhysicalKey.Escape : PhysicalKey.Enter;
            dialog.KeyPress(key, RawInputModifiers.None, physicalKey, null);
            (await operation).Should().Be(expected);
            owner.IsVisible.Should().BeFalse();
        }
        finally
        {
            dialog.Close();
            owner.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Long_message_scrolls_while_the_close_action_stays_in_the_small_viewport()
    {
        var fixture = new GamebookFixture();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var dialog = new WindowFactory().Create<MessageDialog>();
        var request = fixture.Create<MessageRequest>() with { Message = fixture.Data.Lorem.Paragraphs(100) };
        dialog.Configure(request);
        var operation = new DialogHost().ShowMessageAsync(dialog, null, TestContext.Current.CancellationToken);
        try
        {
            dialog.SizeToContent = SizeToContent.Manual;
            dialog.Width = 320;
            dialog.Height = 240;
            dialog.UpdateLayout();
            var scroll = dialog.GetLogicalDescendants().OfType<ScrollViewer>().Single();
            scroll.Extent.Height.Should().BeGreaterThan(scroll.Viewport.Height);
            var close = dialog.GetLogicalDescendants().OfType<Button>().Single();
            var position = close.TranslatePoint(default, dialog)!.Value;
            (position.Y + close.Bounds.Height).Should().BeLessThanOrEqualTo(dialog.ClientSize.Height);
        }
        finally
        {
            dialog.Close();
            await operation;
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Ownerless_confirmation_closed_without_confirming_returns_cancelled()
    {
        var fixture = new GamebookFixture();
        var dialog = new WindowFactory().Create<ConfirmationDialog>();
        dialog.Configure(fixture.Create<ConfirmationRequest>());
        var operation = new DialogHost().ShowConfirmationAsync(dialog, null, TestContext.Current.CancellationToken);
        dialog.IsVisible.Should().BeTrue();
        dialog.Close();
        (await operation).Should().Be(ConfirmationResult.Cancelled);
    }

    [AvaloniaFact]
    public async Task Confirm_button_returns_explicit_confirmation()
    {
        var fixture = new GamebookFixture();
        var request = fixture.Create<ConfirmationRequest>();
        var dialog = new WindowFactory().Create<ConfirmationDialog>();
        dialog.Configure(request);
        var operation = new DialogHost().ShowConfirmationAsync(dialog, null, TestContext.Current.CancellationToken);
        dialog.GetLogicalDescendants().OfType<Button>().Single(button => Equals(button.Content, request.ConfirmText))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        (await operation).Should().Be(ConfirmationResult.Confirmed);
    }

    [AvaloniaFact]
    public async Task Background_cancellation_waits_until_the_modeless_message_is_closed()
    {
        var fixture = new GamebookFixture();
        var dialog = new WindowFactory().Create<MessageDialog>();
        dialog.Configure(fixture.Create<MessageRequest>());
        using var cancellation = new CancellationTokenSource();
        var operation = new DialogHost().ShowMessageAsync(dialog, null, cancellation.Token);
        await Task.Run(cancellation.Cancel, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        await FluentActions.Awaiting(() => operation).Should().ThrowAsync<OperationCanceledException>();
        dialog.IsVisible.Should().BeFalse();
    }
}
