using AutoFixture;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using GameBook.Testing.Common;
using Gamebook.UI.Icons;

namespace Gamebook.Desktop.Tests;

[Collection(nameof(AvaloniaTestCollection))]
[Trait("Category", "Component")]
public sealed class IconPresentationTests
{
    public enum ThemeVariantKind
    {
        Light,
        Dark,
    }

    [AvaloniaFact]
    public void Icon_only_choice_controls_keep_accessible_names_and_support_keyboard_activation()
    {
        var fixture = new Editor.EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        var first = model.AddChoice();
        first.Text = fixture.Data.Lorem.Sentence();
        var second = model.AddChoice();
        second.Text = fixture.Data.Lorem.Sentence();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        var window = new Window { Content = view };
        try
        {
            window.Show();
            window.UpdateLayout();
            var moveDown = FindChoiceButton(view, first, "Move choice down");
            ControlAutomationPeer.CreatePeerForElement(moveDown)!.GetName().Should().Be("Move choice down");
            ToolTip.GetTip(moveDown).Should().Be("Move choice down");
            ActivateWithKeyboard(window, moveDown);
            model.Choices.Should().Equal(second, first);

            window.UpdateLayout();
            var remove = FindChoiceButton(view, first, "Remove choice");
            ControlAutomationPeer.CreatePeerForElement(remove)!.GetName().Should().Be("Remove choice");
            ActivateWithKeyboard(window, remove);
            model.Choices.Should().ContainSingle().Which.Should().BeSameAs(second);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(ThemeVariantKind.Light)]
    [InlineData(ThemeVariantKind.Dark)]
    public void Shared_symbols_render_vector_images_and_follow_the_parent_font_and_colour(ThemeVariantKind variant)
    {
        var fixture = new GamebookFixture();
        var theme = new FluentTheme();
        var previousTheme = Avalonia.Application.Current!.RequestedThemeVariant;
        Avalonia.Application.Current.Styles.Add(theme);
        Avalonia.Application.Current.RequestedThemeVariant = variant == ThemeVariantKind.Light ? ThemeVariant.Light : ThemeVariant.Dark;
        var fontSize = fixture.Data.Random.Int(18, 28);
        var brush = new SolidColorBrush(Color.FromRgb(fixture.Data.Random.Byte(), fixture.Data.Random.Byte(), fixture.Data.Random.Byte()));
        var icons = Enum.GetValues<IconSymbol>().Where(symbol => symbol != IconSymbol.None).Select(symbol => new SymbolIcon { Symbol = symbol }).ToArray();
        var content = new StackPanel();
        foreach (var icon in icons)
        {
            content.Children.Add(icon);
        }

        var window = new Window { Content = content, FontSize = fontSize, SizeToContent = SizeToContent.WidthAndHeight };
        try
        {
            window.Show();
            window.UpdateLayout();
            foreach (var icon in icons)
            {
                var image = icon.GetVisualDescendants().OfType<Image>().Should().ContainSingle().Which;
                image.Source.Should().BeAssignableTo<DrawingImage>().Which.Drawing.Should().NotBeNull();
                image.Bounds.Width.Should().BePositive();
                image.Bounds.Height.Should().BePositive();
                Math.Max(image.Bounds.Width, image.Bounds.Height).Should().Be(fontSize);
                icon.Foreground.Should().BeSameAs(window.Foreground);
                icon.Focusable.Should().BeFalse();
                icon.IsHitTestVisible.Should().BeFalse();
            }

            window.Foreground = brush;
            icons.Should().OnlyContain(icon => ReferenceEquals(icon.Foreground, brush));
            window.FontSize = fontSize * 2;
            window.UpdateLayout();
            var resized = icons.First().GetVisualDescendants().OfType<Image>().Single();
            Math.Max(resized.Bounds.Width, resized.Bounds.Height).Should().Be(fontSize * 2);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
            Avalonia.Application.Current.RequestedThemeVariant = previousTheme;
        }
    }

    private static Button FindChoiceButton(Control view, ChoiceDraftViewModel choice, string name) =>
        view.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Tag, choice) && AutomationProperties.GetName(button) == name);

    private static void ActivateWithKeyboard(Window window, Button button)
    {
        button.BringIntoView();
        button.Focus().Should().BeTrue();
        window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
        window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
    }
}
