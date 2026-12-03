using AutoFixture;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using Gamebook.UI.Palettes;

namespace Gamebook.Desktop.Tests.Component.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class NamedCharacterColourTests
{
    [AvaloniaFact]
    public async Task Named_colours_synchronise_with_custom_controls_and_stay_pending_until_applied()
    {
        var fixture = new EditorFixture();
        var red = NamedColors.All.Single(choice => choice.Name == "Red");
        var blue = NamedColors.All.Single(choice => choice.Name == "Blue");
        var character = fixture.Create<Character>() with { Color = red.Color };
        var other = fixture.Create<Character>();
        fixture.Store.Characters.AddRange([character, other]);
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        var item = model.Items.Single(candidate => candidate.Name == character.Name);
        model.Selected = item;
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new CharactersView { DataContext = model };
        var window = new Window { Content = view };
        try
        {
            window.Show();
            var choices = view.FindControl<ComboBox>("NamedColourBox");

            choices.Should().NotBeNull("named colours should be available alongside the custom colour controls");
            choices!.Items.Should().NotBeEmpty();
            choices.SelectedItem.Should().BeSameAs(red);
            choices.SelectedItem = blue;

            view.FindControl<TextBox>("HexBox")!.Text.Should().Be(blue.Color.Hex);
            view.FindControl<NumericUpDown>("BlueBox")!.Value.Should().Be(blue.Color.B);
            view.FindControl<ColorPicker>("Picker")!.Color.Should().Be(blue.SwatchBrush.Color);
            item.IsColorPending.Should().BeTrue();
            fixture.Store.Characters.Single(saved => saved.Name == character.Name).Color.Should().Be(red.Color);

            model.Selected = model.Items.Single(candidate => candidate.Name == other.Name);
            choices.SelectedItem.Should().BeNull("the other character uses a custom RGB colour");
            model.Selected = item;
            choices.SelectedItem.Should().BeSameAs(blue);

            view.FindControl<TextBox>("HexBox")!.Text = fixture.Data.Random.String2(fixture.RepeatCount, "ghijklmnopqrstuvwxyz");
            choices.SelectedItem.Should().BeNull();
            view.FindControl<Button>("ApplyButton")!.IsEnabled.Should().BeFalse();
            choices.SelectedItem = blue;
            item.ColorEditor.HexError.Should().BeEmpty();
            view.FindControl<TextBox>("HexBox")!.Text.Should().Be(blue.Color.Hex);

            const string shortRedHex = "#f00";
            view.FindControl<TextBox>("HexBox")!.Text = shortRedHex;
            choices.SelectedItem.Should().BeSameAs(red);
            view.FindControl<TextBox>("HexBox")!.Text.Should().Be(shortRedHex);

            choices.SelectedItem = blue;
            view.FindControl<Button>("RevertButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            choices.SelectedItem.Should().BeSameAs(red);
            item.HasPendingColour.Should().BeFalse();

            choices.SelectedItem = blue;
            await model.ApplyColorAsync(item, TestContext.Current.CancellationToken);
            choices.SelectedItem.Should().BeSameAs(blue);
            item.HasPendingColour.Should().BeFalse();
            fixture.Store.Characters.Single(saved => saved.Name == character.Name).Color.Should().Be(blue.Color);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Named_colour_dropdown_supports_keyboard_selection()
    {
        var fixture = new EditorFixture();
        var opening = NamedColors.All.First();
        fixture.Store.Characters.Add(fixture.Create<Character>() with { Color = opening.Color });
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        model.Selected = model.Items.Single();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new CharactersView { DataContext = model };
        var window = new Window { Content = view };
        try
        {
            window.Show();
            window.UpdateLayout();
            var choices = view.FindControl<ComboBox>("NamedColourBox")!;
            choices.Focus();
            window.KeyPress(Key.F4, RawInputModifiers.None, PhysicalKey.F4, null);
            window.KeyRelease(Key.F4, RawInputModifiers.None, PhysicalKey.F4, null);
            Dispatcher.UIThread.RunJobs();
            choices.IsDropDownOpen.Should().BeTrue();
            window.KeyPress(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            window.KeyRelease(Key.Down, RawInputModifiers.None, PhysicalKey.ArrowDown, null);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);

            var selected = NamedColors.All.Skip(1).First();
            choices.SelectedItem.Should().BeSameAs(selected);
            choices.IsDropDownOpen.Should().BeFalse();
            model.Selected.Color.Should().Be(selected.Color);
            model.Selected.PersistedColor.Should().Be(opening.Color);
            var peer = ControlAutomationPeer.CreatePeerForElement(choices)!;
            ((IValueProvider)peer).Value.Should().Be(selected.Name);

            choices.Focus();
            window.KeyTextInput("Blue");
            choices.SelectedItem.Should().BeSameAs(NamedColors.All.Single(choice => choice.Name == "Blue"));
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }
}
