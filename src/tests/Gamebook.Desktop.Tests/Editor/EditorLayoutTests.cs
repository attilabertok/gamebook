using AutoFixture;
using AutoFixture.Kernel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using Gamebook.UI;
using EditorWindow = Gamebook.Editor.MainWindow;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
[Trait("Category", "Component")]
public sealed class EditorLayoutTests(ITestOutputHelper output)
{
    [AvaloniaTheory]
    [InlineData(320, 240)]
    [InlineData(640, 480)]
    [InlineData(960, 640)]
    public async Task Toolbar_and_footer_keep_entry_actions_reachable(int width, int height)
    {
        var fixture = new EditorFixture();
        var entry = fixture.Create<Entry>();
        fixture.Store.Replace(entry);
        var model = fixture.Create<MainWindowViewModel>();
        fixture.Inject(model);
        using var lifetime = new WindowOperationLifetime();
        fixture.Inject<IWindowOperationLifetime>(lifetime);
        fixture.Inject<IEditorDraftConfirmationService>(fixture.Create<EditorDraftConfirmationService>());
        fixture.Customize<EditorWindow>(composer => composer.FromFactory(new AutoFixture.Kernel.MethodInvoker(new GreedyConstructorQuery())).OmitAutoProperties());
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.Create<EditorWindow>();
        try
        {
            window.Show();
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            await model.SelectEntryAsync(entry.Id, TestContext.Current.CancellationToken);
            model.EntryEditor.Prose = fixture.Data.Lorem.Paragraphs(fixture.RepeatCount);
            foreach (var paragraph in fixture.CreateMany<Paragraph>())
            {
                model.EntryEditor.AddChoice().Text = paragraph.Text;
            }

            window.SizeToContent = SizeToContent.Manual;
            window.MinWidth = width;
            window.MinHeight = height;
            window.MaxWidth = width;
            window.MaxHeight = height;
            window.Width = width;
            window.Height = height;
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            output.WriteLine($"Requested {width}×{height}; properties {window.Width}×{window.Height}, mode {window.SizeToContent}, state {window.WindowState}; client {window.ClientSize}; toolbar {window.FindControl<WrapPanel>("EntryToolbar")?.Bounds}; editor {window.FindControl<EntryEditorView>("EntryEditor")?.Bounds}");
            window.ClientSize.Width.Should().Be(width);
            window.ClientSize.Height.Should().Be(height);
            var save = window.FindControl<Button>("SaveEntryButton")!;
            save.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            window.FindControl<TabControl>("WorkspaceTabs")!.SelectedIndex.Should().Be(0);
            save.IsEffectivelyVisible.Should().BeTrue();
            save.Bounds.Width.Should().BePositive();
            TopLevel.GetTopLevel(save).Should().Be(window);
            var position = save.TranslatePoint(default, window)!.Value;
            position.X.Should().BeGreaterThanOrEqualTo(0);
            position.Y.Should().BeGreaterThanOrEqualTo(0);
            (position.Y + save.Bounds.Height).Should().BeLessThanOrEqualTo(window.ClientSize.Height);
            var toolbar = window.FindControl<WrapPanel>("EntryToolbar");
            toolbar.Should().NotBeNull();
            var tools = toolbar!.Children.OfType<Button>().ToArray();
            tools.Select(CommandName).Should().Equal("Back", "Forward", "New entry", "New chapter…", "New scene…");
            tools[0].Bounds.Height.Should().Be(tools[2].Bounds.Height);
            var footer = window.FindControl<StackPanel>("EntryFooter")!;
            footer.Children.OfType<Button>().Select(CommandName).Should().Equal("Save entry", "Save and new entry", "Preview entry", "Playtest from here", "Delete entry");
            var tree = window.FindControl<TreeView>("EntryTree")!;
            tree.Bounds.Width.Should().BeApproximately(window.FindControl<TextBox>("EntrySearch")!.Bounds.Width, 1);
            foreach (var button in toolbar.GetLogicalDescendants().OfType<Button>())
            {
                button.BringIntoView();
                Dispatcher.UIThread.RunJobs();
                var point = button.TranslatePoint(default, window)!.Value;
                point.X.Should().BeGreaterThanOrEqualTo(0);
                (point.X + button.Bounds.Width).Should().BeLessThanOrEqualTo(window.ClientSize.Width);
                (point.Y + button.Bounds.Height).Should().BeLessThanOrEqualTo(window.ClientSize.Height);
            }

            var saveAndNew = window.FindControl<Button>("SaveAndNewEntryButton")!;
            save.Focus();
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            saveAndNew.IsFocused.Should().BeTrue();
            window.KeyPress(Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null);
            save.IsFocused.Should().BeTrue();
            var delete = window.FindControl<Button>("DeleteEntryButton")!;
            delete.BringIntoView();
            Dispatcher.UIThread.RunJobs();
            delete.Flyout.Should().BeNull();
            delete.IsEnabled.Should().BeTrue();
            window.FindControl<EntryEditorView>("EntryEditor")!.Bounds.Height.Should().BePositive("commands must leave space for the editor");
            model.EntryEditor.NewEntry();
            delete.IsEnabled.Should().BeFalse("deletion stays discoverable but unavailable for a new entry");
        }
        finally
        {
            model.EntryEditor.NewEntry();
            window.Close();
            await lifetime.ShutdownAsync();
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (window.IsVisible)
                {
                    window.Close();
                }
            });
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    private static string CommandName(Button button) =>
        Avalonia.Automation.AutomationProperties.GetName(button) ?? (string)button.Content!;
}
