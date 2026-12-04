using AutoFixture;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.Tests.Component.UI.Layout;
using Gamebook.Domain.Entries;
using Gamebook.Editor.TargetSelection;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;

namespace Gamebook.Desktop.Tests.Component.Editor.TargetSelection;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class TargetPickerInteractionTests
{
    public enum CompletionAction
    {
        Select,
        Escape,
        Close,
    }

    [AvaloniaTheory]
    [InlineData(320, 240)]
    [InlineData(640, 480)]
    [InlineData(960, 640)]
    public async Task Placeholder_Enter_does_not_select_an_existing_target_and_creation_is_explicit(int width, int height)
    {
        var fixture = new GamebookFixture();
        fixture.Inject<IEnumerable<EntryId>>(fixture.CreateMany<EntryId>().ToArray());
        fixture.Inject(PlaceholderCreation.Allowed);
        fixture.Customize<TargetPickerViewModel>(composer => composer.OmitAutoProperties());
        var model = fixture.Create<TargetPickerViewModel>();
        model.SelectedTarget = model.FilteredTargets.First();
        var created = fixture.Create<EntryId>();
        model.PlaceholderAct = created.Act.Value;
        model.PlaceholderChapter = created.Chapter.Value;
        model.PlaceholderScene = created.Scene.Value;
        model.PlaceholderCode = created.Code.Value;
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var owner = new Window();
        owner.Show();
        var dialog = new WindowFactory().Create<TargetPickerDialog>();
        dialog.DataContext = model;
        var operation = dialog.ShowDialog<TargetPickerDialogResult?>(owner);
        try
        {
            ButtonPlacementTests.Resize(dialog, width, height);
            var code = dialog.GetLogicalDescendants().OfType<TextBox>().Single(box => AutomationProperties.GetName(box) == "Target entry code");
            code.Focus();
            Dispatcher.UIThread.RunJobs();
            dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            dialog.IsVisible.Should().BeTrue("typing in placeholder fields must never select an existing target");

            var footer = dialog.FindControl<WrapPanel>("TargetPickerFooter");
            footer.Should().NotBeNull();
            footer!.Children.OfType<Button>().Select(button => button.Content).Should().Equal("Select target", "Cancel");
            foreach (var action in footer.Children.OfType<Button>())
            {
                ButtonPlacementTests.AssertReachable(action, dialog);
            }

            var create = dialog.FindControl<Button>("CreatePlaceholderButton")!;
            create.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            ButtonPlacementTests.AssertReachable(create, dialog);
            create.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var result = await operation;
            result.Should().NotBeNull();
            result!.Action.Should().Be(TargetSelectionAction.CreatePlaceholder);
            result.EntryId.Should().Be(created);
        }
        finally
        {
            dialog.Close();
            await operation;
            owner.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(CompletionAction.Select)]
    [InlineData(CompletionAction.Escape)]
    [InlineData(CompletionAction.Close)]
    public async Task Selection_and_cancellation_do_not_create_placeholders(CompletionAction action)
    {
        var fixture = new GamebookFixture();
        var model = new TargetPickerViewModel(fixture.CreateMany<EntryId>(), PlaceholderCreation.Disabled);
        model.SelectedTarget = model.FilteredTargets.First();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var owner = new Window();
        owner.Show();
        var dialog = new WindowFactory().Create<TargetPickerDialog>();
        dialog.DataContext = model;
        var operation = dialog.ShowDialog<TargetPickerDialogResult?>(owner);
        try
        {
            dialog.FindControl<Button>("CreatePlaceholderButton")!.IsEffectivelyVisible.Should().BeFalse();
            if (action == CompletionAction.Select)
            {
                dialog.FindControl<Button>("SelectTargetButton")!.Focus();
                dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                var result = await operation;
                result.Should().NotBeNull();
                result!.Action.Should().Be(TargetSelectionAction.SelectExisting);
                result.EntryId.Should().Be(model.SelectedEntryId);
            }
            else
            {
                if (action == CompletionAction.Escape)
                {
                    dialog.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                }
                else
                {
                    dialog.Close();
                }

                (await operation).Should().BeNull();
            }
        }
        finally
        {
            dialog.Close();
            owner.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }
}
