using AutoFixture;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Workspace;
using EditorWindow = Gamebook.Editor.Workspace.MainWindow;

namespace Gamebook.Desktop.Tests.Component.Editor.Entries;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class EntryEditorViewTests
{
    [AvaloniaFact]
    public async Task Story_text_help_opens_from_the_keyboard_and_leaves_the_draft_editable()
    {
        var dialogs = new DialogService();
        var fixture = new EditorFixture(dialogs: dialogs);
        var model = fixture.Create<MainWindowViewModel>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = new EditorWindow(model, dialogs) { SizeToContent = SizeToContent.Manual, Width = 800, Height = 600 };
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.Show();
            window.UpdateLayout();
            var view = window.FindControl<EntryEditorView>("EntryEditor")!;
            view.GetVisualDescendants().OfType<TextBlock>().Should().NotContain(block => block.Text != null && block.Text.Contains("[Name]"));
            var help = view.GetVisualDescendants().OfType<Button>().Should().ContainSingle(button => AutomationProperties.GetName(button) == "Story text help").Which;
            help.Focus().Should().BeTrue();
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);

            var dialog = window.OwnedWindows.Should().ContainSingle().Which;
            dialog.IsDialog.Should().BeFalse();
            dialog.GetVisualDescendants().OfType<TextBlock>().Should().Contain(block => block.Text != null && block.Text.Contains("[Name]") && block.Text.Contains("@"));
            window.Activate();
            view.FindControl<TextBox>("ProseBox")!.Focus().Should().BeTrue();
            var draft = fixture.Data.Lorem.Sentence();
            window.KeyTextInput(draft);
            model.EntryEditor.Prose.Should().Be(draft);
            dialog.IsVisible.Should().BeTrue();
        }
        finally
        {
            model.NewEntry();
            window.Close();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(640)]
    [InlineData(210)]
    public void Each_choice_keeps_its_destination_under_the_text_and_actions_on_the_right(int width)
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        var choice = model.AddChoice();
        choice.Text = fixture.Data.Lorem.Sentence();
        choice.Target = fixture.Create<EntryId>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        var window = new Window { Content = view, Width = width, Height = 480 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var controls = view.GetVisualDescendants().OfType<Control>().Where(control => ReferenceEquals(control.DataContext, choice)).ToList();
            var text = Bounds(controls.OfType<TextBox>().Single(box => box.Name == "ChoiceTextBox"));
            var destination = Bounds(controls.OfType<Button>().Single(button => button.Name == "ChoiceTargetButton"));
            var open = Bounds(controls.OfType<Button>().Single(button => Equals(button.Content, "Open target")));
            var up = Bounds(controls.OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Move choice up"));
            var down = Bounds(controls.OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Move choice down"));
            var delete = Bounds(controls.OfType<Button>().Single(button => AutomationProperties.GetName(button) == "Remove choice"));

            destination.Y.Should().BeGreaterThanOrEqualTo(text.Bottom);
            open.Y.Should().BeGreaterThanOrEqualTo(text.Bottom);
            up.X.Should().BeGreaterThanOrEqualTo(text.Right);
            up.Y.Should().Be(text.Y);
            down.Y.Should().Be(up.Y);
            down.X.Should().BeGreaterThanOrEqualTo(up.Right);
            delete.Y.Should().BeGreaterThanOrEqualTo(down.Bottom);
            delete.X.Should().BeGreaterThanOrEqualTo(Math.Max(destination.Right, open.Right));
            down.Right.Should().BeLessThanOrEqualTo(view.Bounds.Width);
            text.Width.Should().BePositive();
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }

        Rect Bounds(Control control) => new(control.TranslatePoint(default, view)!.Value, control.Bounds.Size);
    }

    [AvaloniaTheory]
    [InlineData(320, 240)]
    [InlineData(640, 480)]
    [InlineData(960, 640)]
    public void Responsive_choice_header_stays_visible_while_the_choice_list_scrolls(int width, int height)
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        for (var index = 0; index < 20; index++)
        {
            model.AddChoice().Text = fixture.Data.Lorem.Sentence();
        }

        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window
        {
            Content = view,
            SizeToContent = SizeToContent.Manual,
            Width = width,
            Height = height,
        };
        try
        {
            window.Show();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var layout = view.FindControl<Control>("ResponsiveLayoutHost");
            layout.Should().NotBeNull("the enabled flag selects the responsive layout");
            var header = view.FindControl<Control>("ChoicesHeader");
            var add = view.FindControl<Button>("AddChoiceButton");
            var choices = view.FindControl<ScrollViewer>("ChoiceListViewport");
            header.Should().NotBeNull();
            add.Should().NotBeNull();
            choices.Should().NotBeNull();
            choices!.Extent.Height.Should().BeGreaterThan(choices.Viewport.Height);

            var headerPosition = header!.TranslatePoint(default, layout!)!.Value;
            var addPosition = add!.TranslatePoint(default, layout!)!.Value;
            var firstChoice = view.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Name == "ChoiceTextBox" && ReferenceEquals(box.DataContext, model.Choices[0]));
            var initialChoicePosition = firstChoice.TranslatePoint(default, layout!)!.Value;
            var bottomChoicePosition = initialChoicePosition;

            foreach (var offset in new[] { 0d, choices.ScrollBarMaximum.Y / 2, choices.ScrollBarMaximum.Y })
            {
                choices.Offset = new Vector(0, offset);
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                header!.TranslatePoint(default, layout!)!.Value.Should().Be(headerPosition);
                add!.TranslatePoint(default, layout!)!.Value.Should().Be(addPosition);
                (headerPosition.Y + header.Bounds.Height).Should().BeLessThanOrEqualTo(layout!.Bounds.Height);
                (addPosition.Y + add.Bounds.Height).Should().BeLessThanOrEqualTo(layout.Bounds.Height);
                header.IsEffectivelyVisible.Should().BeTrue();
                add.IsEffectivelyVisible.Should().BeTrue();
                add.IsEnabled.Should().BeTrue();
                if (offset == choices.ScrollBarMaximum.Y)
                {
                    bottomChoicePosition = firstChoice.TranslatePoint(default, layout)!.Value;
                }
            }

            bottomChoicePosition.Y.Should().BeLessThan(initialChoicePosition.Y, "the choice content must move under the fixed header");
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public void Responsive_choice_layout_remains_bounded_when_resized_in_both_directions()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        for (var index = 0; index < 20; index++)
        {
            model.AddChoice().Text = fixture.Data.Lorem.Sentence();
        }

        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window
        {
            Content = view,
            SizeToContent = SizeToContent.Manual,
            Width = 640,
            Height = 480,
        };
        try
        {
            window.Show();
            SettleLayout(window);
            foreach (var (width, height) in new[] { (960d, 640d), (640d, 480d) })
            {
                window.Width = width;
                window.Height = height;
                SettleLayout(window);

                var header = view.FindControl<Control>("ChoicesHeader")!;
                var add = view.FindControl<Button>("AddChoiceButton")!;
                var choices = view.FindControl<ScrollViewer>("ChoiceListViewport")!;
                choices.Extent.Height.Should().BeGreaterThan(choices.Viewport.Height);
                var headerPosition = header.TranslatePoint(default, view)!.Value;
                var addPosition = add.TranslatePoint(default, view)!.Value;
                header.IsEffectivelyVisible.Should().BeTrue();
                add.IsEffectivelyVisible.Should().BeTrue();

                choices.Offset = new Vector(0, choices.ScrollBarMaximum.Y);
                SettleLayout(window);

                header.TranslatePoint(default, view)!.Value.Should().Be(headerPosition);
                add.TranslatePoint(default, view)!.Value.Should().Be(addPosition);
                header.IsEffectivelyVisible.Should().BeTrue();
                add.IsEffectivelyVisible.Should().BeTrue();
            }
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(0d, Key.Enter, PhysicalKey.Enter)]
    [InlineData(0.5d, Key.Space, PhysicalKey.Space)]
    [InlineData(1d, Key.Enter, PhysicalKey.Enter)]
    public void Keyboard_add_reveals_and_focuses_the_new_choice_at_any_scroll_offset(
        double scrollFraction,
        Key key,
        PhysicalKey physicalKey)
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        for (var index = 0; index < 20; index++)
        {
            model.AddChoice().Text = fixture.Data.Lorem.Sentence();
        }

        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window
        {
            Content = view,
            SizeToContent = SizeToContent.Manual,
            Width = 640,
            Height = 480,
        };
        try
        {
            window.Show();
            SettleLayout(window);
            var choices = view.FindControl<ScrollViewer>("ChoiceListViewport")!;
            choices.Offset = new Vector(0, choices.ScrollBarMaximum.Y * scrollFraction);
            SettleLayout(window);
            var add = view.FindControl<Button>("AddChoiceButton")!;
            add.Focus().Should().BeTrue();
            var previousCount = model.Choices.Count;

            window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
            window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
            SettleLayout(window);

            model.Choices.Should().HaveCount(previousCount + 1);
            var latestChoice = model.Choices[^1];
            var textBox = view.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Name == "ChoiceTextBox" && ReferenceEquals(box.DataContext, latestChoice));
            textBox.IsFocused.Should().BeTrue();
            var typedText = fixture.Data.Lorem.Sentence();
            window.KeyTextInput(typedText);
            latestChoice.Text.Should().Be(typedText, "the revealed editor must accept typing immediately");
            var position = textBox.TranslatePoint(default, choices)!.Value;
            position.Y.Should().BeGreaterThanOrEqualTo(0);
            (position.Y + textBox.Bounds.Height).Should().BeLessThanOrEqualTo(choices.Viewport.Height);
            add.IsEffectivelyVisible.Should().BeTrue();

            add.Focus().Should().BeTrue();
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            SettleLayout(window);
            model.Choices.Should().HaveCount(previousCount + 2);
            var secondChoiceText = view.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Name == "ChoiceTextBox" && ReferenceEquals(box.DataContext, model.Choices[^1]));
            secondChoiceText.IsFocused.Should().BeTrue();
            var secondPosition = secondChoiceText.TranslatePoint(default, choices)!.Value;
            secondPosition.Y.Should().BeGreaterThanOrEqualTo(0);
            (secondPosition.Y + secondChoiceText.Bounds.Height).Should().BeLessThanOrEqualTo(choices.Viewport.Height);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public void Mouse_add_from_an_empty_choice_list_focuses_the_first_choice_text()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window
        {
            Content = view,
            SizeToContent = SizeToContent.Manual,
            Width = 640,
            Height = 480,
        };
        try
        {
            window.Show();
            SettleLayout(window);
            var add = view.FindControl<Button>("AddChoiceButton")!;
            var point = add.TranslatePoint(new Point(add.Bounds.Width / 2, add.Bounds.Height / 2), window)!.Value;
            window.MouseMove(point);
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            SettleLayout(window);

            model.Choices.Should().ContainSingle();
            var textBox = view.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Name == "ChoiceTextBox" && ReferenceEquals(box.DataContext, model.Choices[0]));
            textBox.IsFocused.Should().BeTrue();
            var choices = view.FindControl<ScrollViewer>("ChoiceListViewport")!;
            var position = textBox.TranslatePoint(default, choices)!.Value;
            position.Y.Should().BeGreaterThanOrEqualTo(0);
            (position.Y + textBox.Bounds.Height).Should().BeLessThanOrEqualTo(choices.Viewport.Height);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public void Legacy_add_keeps_the_existing_add_and_focus_behavior()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        var window = new Window
        {
            Content = view,
            SizeToContent = SizeToContent.Manual,
            Width = 640,
            Height = 480,
        };
        try
        {
            window.Show();
            SettleLayout(window);
            view.FindControl<Button>("AddChoiceButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            SettleLayout(window);

            model.Choices.Should().ContainSingle();
            var textBox = view.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Name == "ChoiceTextBox" && ReferenceEquals(box.DataContext, model.Choices[0]));
            textBox.IsFocused.Should().BeTrue();
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task First_location_error_remains_reachable_in_the_upper_scroll_viewport()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window
        {
            Content = view,
            SizeToContent = SizeToContent.Manual,
            Width = 640,
            Height = 480,
        };
        try
        {
            window.Show();
            SettleLayout(window);
            var upper = view.FindControl<ScrollViewer>("UpperFormViewport")!;
            upper.Offset = new Vector(0, upper.ScrollBarMaximum.Y);
            SettleLayout(window);

            view.FocusFirstError();
            SettleLayout(window);

            var act = view.FindControl<AutoCompleteBox>("ActBox")!;
            var input = act.GetVisualDescendants().OfType<TextBox>().Single();
            input.IsFocused.Should().BeTrue();
            var position = input.TranslatePoint(default, upper)!.Value;
            position.Y.Should().BeGreaterThanOrEqualTo(0);
            (position.Y + input.Bounds.Height).Should().BeLessThanOrEqualTo(upper.Viewport.Height);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Choice_target_error_scrolls_into_view_and_receives_focus()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        model.Act = "Act";
        model.Chapter = "Chapter";
        model.Scene = "Scene";
        model.Code = "Entry";
        for (var index = 0; index < 12; index++)
        {
            var choice = model.AddChoice();
            choice.Text = fixture.Data.Lorem.Sentence();
            if (index < 11)
            {
                choice.Target = fixture.Create<EntryId>();
            }
        }

        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        var missingTargetChoice = model.Choices[^1];
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window
        {
            Content = view,
            SizeToContent = SizeToContent.Manual,
            Width = 640,
            Height = 480,
        };
        try
        {
            window.Show();
            SettleLayout(window);
            var choices = view.FindControl<ScrollViewer>("ChoiceListViewport")!;
            choices.Offset = new Vector(0, 0);
            SettleLayout(window);

            view.FocusFirstError();
            SettleLayout(window);

            var target = view.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Name == "ChoiceTargetButton" && ReferenceEquals(button.DataContext, missingTargetChoice));
            target.IsFocused.Should().BeTrue();
            var position = target.TranslatePoint(default, choices)!.Value;
            position.Y.Should().BeGreaterThanOrEqualTo(0);
            (position.Y + target.Bounds.Height).Should().BeLessThanOrEqualTo(choices.Viewport.Height);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Choice_text_error_scrolls_into_view_and_receives_focus()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        model.Act = "Act";
        model.Chapter = "Chapter";
        model.Scene = "Scene";
        model.Code = "Entry";
        for (var index = 0; index < 12; index++)
        {
            var choice = model.AddChoice();
            if (index < 11)
            {
                choice.Text = fixture.Data.Lorem.Sentence();
                choice.Target = fixture.Create<EntryId>();
            }
        }

        (await model.SaveAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        var invalidChoice = model.Choices[^1];
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window
        {
            Content = view,
            SizeToContent = SizeToContent.Manual,
            Width = 640,
            Height = 480,
        };
        try
        {
            window.Show();
            SettleLayout(window);
            var choices = view.FindControl<ScrollViewer>("ChoiceListViewport")!;
            choices.Offset = new Vector(0, 0);
            SettleLayout(window);

            view.FocusFirstError();
            SettleLayout(window);

            var text = view.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Name == "ChoiceTextBox" && ReferenceEquals(box.DataContext, invalidChoice));
            text.IsFocused.Should().BeTrue();
            var position = text.TranslatePoint(default, choices)!.Value;
            position.Y.Should().BeGreaterThanOrEqualTo(0);
            (position.Y + text.Bounds.Height).Should().BeLessThanOrEqualTo(choices.Viewport.Height);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public void Rapid_adds_after_removal_focus_only_the_latest_choice()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window { Content = view, Width = 640, Height = 480 };
        try
        {
            window.Show();
            SettleLayout(window);
            var add = view.FindControl<Button>("AddChoiceButton")!;
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var removedChoice = model.Choices[^1];
            model.RemoveChoice(removedChoice);
            add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var latestChoice = model.Choices[^1];
            SettleLayout(window);

            model.Choices.Should().ContainSingle();
            var latestText = view.GetVisualDescendants().OfType<TextBox>()
                .Single(box => box.Name == "ChoiceTextBox" && ReferenceEquals(box.DataContext, latestChoice));
            latestText.IsFocused.Should().BeTrue();
            view.GetVisualDescendants().OfType<TextBox>()
                .Should().NotContain(box => ReferenceEquals(box.DataContext, removedChoice));
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public void Pending_choice_focus_is_abandoned_when_the_editor_changes()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window { Content = view, Width = 640, Height = 480 };
        try
        {
            window.Show();
            SettleLayout(window);
            view.FindControl<Button>("AddChoiceButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var otherEditor = new EditorFixture().Create<EntryEditorViewModel>();
            otherEditor.AddChoice().Text = fixture.Data.Lorem.Sentence();
            view.DataContext = otherEditor;
            SettleLayout(window);

            view.GetVisualDescendants().OfType<TextBox>()
                .Where(box => box.Name == "ChoiceTextBox")
                .Should().NotContain(box => box.IsFocused);
            model.Choices.Should().ContainSingle("the pending action must not mutate the replacement editor");
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public void Pending_choice_focus_is_abandoned_when_the_same_editor_starts_a_new_entry()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window { Content = view, Width = 640, Height = 480 };
        try
        {
            window.Show();
            SettleLayout(window);
            view.FindControl<Button>("AddChoiceButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            model.NewEntry();
            SettleLayout(window);

            model.Choices.Should().BeEmpty();
            view.GetVisualDescendants().OfType<TextBox>()
                .Where(box => box.Name == "ChoiceTextBox")
                .Should().NotContain(box => box.IsFocused);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public void Pending_choice_focus_is_abandoned_when_the_view_is_closed()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EntryEditorViewModel>();
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var view = new EntryEditorView { DataContext = model };
        view.ConfigureChoiceLayout(true);
        var window = new Window { Content = view, Width = 640, Height = 480 };
        try
        {
            window.Show();
            SettleLayout(window);
            view.FindControl<Button>("AddChoiceButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.Close();
            Dispatcher.UIThread.RunJobs();

            model.Choices.Should().ContainSingle();
            view.GetVisualDescendants().OfType<TextBox>()
                .Where(box => box.Name == "ChoiceTextBox")
                .Should().NotContain(box => box.IsFocused);
        }
        finally
        {
            window.Close();
            Avalonia.Application.Current.Styles.Remove(theme);
        }
    }

    private static void SettleLayout(Window window)
    {
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }
}
