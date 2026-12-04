using AutoFixture;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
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
}
