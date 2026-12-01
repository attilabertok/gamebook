using AutoFixture;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using Gamebook.Infrastructure.Persistence;
using IEditorWindowOperationLifetime = Gamebook.UI.IWindowOperationLifetime;

namespace Gamebook.Desktop.Tests.Editor;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class CharactersViewTests
{
    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task Invalid_hex_can_be_reverted_without_changing_the_saved_colour()
    {
        using var theme = new CharacterWorkspaceTheme();
        var fixture = new EditorFixture();
        var character = fixture.Create<Character>();
        fixture.Store.Characters.Add(character);
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        model.Selected = model.Items.Single();
        var view = new CharactersView { DataContext = model };
        var window = new Window { Content = view };
        try
        {
            window.Show();
            view.FindControl<TextBox>("HexBox")!.Text = fixture.Data.Random.String2(fixture.RepeatCount, "ghijklmnopqrstuvwxyz");
            model.Selected.HasPendingColour.Should().BeTrue();
            model.Selected.IsColorPending.Should().BeFalse();
            var revert = view.FindControl<Button>("RevertButton")!;

            revert.IsEnabled.Should().BeTrue();
            revert.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

            model.Selected.HasPendingColour.Should().BeFalse();
            model.Selected.ColorEditor.Hex.Should().Be(character.Color.Hex);
            fixture.Store.Characters.Single().Color.Should().Be(character.Color);
        }
        finally
        {
            window.Close();
        }
    }

    [Trait("Category", "Component")]
    [AvaloniaFact]
    public void Main_window_has_Entries_and_Characters_tabs()
    {
        var window = CreateWindow(new FakeGamebookStore());

        window.FindControl<TabControl>("WorkspaceTabs")!.Items.OfType<TabItem>().Select(tab => tab.Header)
            .Should().Equal("Entries", "Characters");
        window.GetLogicalDescendants().OfType<CharactersView>().Should().ContainSingle();
    }

    [Trait("Category", "Component")]
    [AvaloniaFact]
    public async Task Both_workspaces_share_the_initial_auto_sized_sidebar()
    {
        using var theme = new CharacterWorkspaceTheme();
        var window = CreateWindow(new FakeGamebookStore());
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.Show();
            window.UpdateLayout();
            var tabs = window.FindControl<TabControl>("WorkspaceTabs")!;
            var entries = window.FindControl<TreeView>("EntryTree")!;
            var width = entries.Bounds.Width;
            width.Should().BePositive();
            tabs.SelectedIndex = 1;
            window.UpdateLayout();
            var characters = window.FindControl<CharactersView>("CharactersPage")!;
            var list = characters.FindControl<ListBox>("CharacterList")!;
            list.Bounds.Width.Should().BeApproximately(width, 1);
            var clientWidth = window.ClientSize.Width;
            window.SizeToContent = SizeToContent.Manual;
            window.Width = clientWidth / 2;
            window.UpdateLayout();
            list.Bounds.Width.Should().BeLessThan(width);
            tabs.SelectedIndex = 0;
            window.UpdateLayout();
            entries.Bounds.Width.Should().BeApproximately(list.Bounds.Width, 1);
        }
        finally
        {
            window.Close();
        }
    }

    [Trait("Category", "Component")]
    [AvaloniaFact]
    public async Task Both_workspaces_keep_the_same_sidebar_width_when_either_splitter_moves()
    {
        using var theme = new CharacterWorkspaceTheme();
        var window = CreateWindow(new FakeGamebookStore());
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.SizeToContent = SizeToContent.Manual;
            window.Width = 960;
            window.Height = 640;
            window.Show();
            window.UpdateLayout();
            var tabs = window.FindControl<TabControl>("WorkspaceTabs")!;
            var entrySidebar = window.FindControl<TreeView>("EntryTree")!;
            var initial = entrySidebar.Bounds.Width;
            ResizeSidebar(window, 48);
            var adjusted = entrySidebar.Bounds.Width;
            adjusted.Should().BeGreaterThan(initial + 20);
            tabs.SelectedIndex = 1;
            window.UpdateLayout();
            var characters = window.FindControl<CharactersView>("CharactersPage")!;
            var list = characters.FindControl<ListBox>("CharacterList")!;
            list.Bounds.Width.Should().BeApproximately(adjusted, 1);
            ResizeSidebar(window, -24);
            var resized = list.Bounds.Width;
            resized.Should().BeLessThan(adjusted - 10);
            tabs.SelectedIndex = 0;
            window.UpdateLayout();
            entrySidebar.Bounds.Width.Should().BeApproximately(resized, 1);
        }
        finally
        {
            window.Close();
        }
    }

    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task Back_and_forward_use_the_active_workspaces_history_after_switching_tabs()
    {
        using var theme = new CharacterWorkspaceTheme();
        var fixture = new EditorFixture();
        var entries = fixture.CreateMany<Entry>(2).ToArray();
        fixture.Store.Replace(entries);
        fixture.Store.Characters.AddRange(fixture.CreateMany<Character>(2));
        var window = CreateWindow(fixture.Store);
        var model = (MainWindowViewModel)window.DataContext!;
        var ct = TestContext.Current.CancellationToken;
        try
        {
            await window.PrepareForDatabaseReplacementAsync(ct);
            window.Show();
            await model.SelectEntryAsync(entries[0].Id, ct);
            await model.Navigation!.NavigateToAsync(entries[1].Id, new EditorNavigationContext(model.SelectEntryAsync, model.SaveAsync, window), ct);

            var tabs = window.FindControl<TabControl>("WorkspaceTabs")!;
            tabs.SelectedIndex = 1;
            window.UpdateLayout();
            var characters = model.Characters.Items.ToArray();
            await model.Characters.TrySelectAsync(characters[0], window, ct);
            await model.Characters.TrySelectAsync(characters[1], window, ct);
            window.KeyPress(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft, null);
            model.Characters.Selected.Should().Be(characters[0]);
            model.SelectedEntryId.Should().Be(entries[1].Id);

            tabs.SelectedIndex = 0;
            window.UpdateLayout();
            window.KeyPress(Key.Left, RawInputModifiers.Alt, PhysicalKey.ArrowLeft, null);
            model.SelectedEntryId.Should().Be(entries[0].Id);
            tabs.SelectedIndex = 1;
            window.UpdateLayout();
            window.KeyPress(Key.Right, RawInputModifiers.Alt, PhysicalKey.ArrowRight, null);
            model.Characters.Selected.Should().Be(characters[1]);
            model.SelectedEntryId.Should().Be(entries[0].Id);
        }
        finally
        {
            window.Close();
        }
    }

    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task Character_toolbar_navigates_and_focuses_new_name_and_the_tabs_group_properties_and_references()
    {
        using var theme = new CharacterWorkspaceTheme();
        var fixture = new EditorFixture();
        fixture.Store.Characters.AddRange(fixture.CreateMany<Character>(2));
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        var view = new CharactersView { DataContext = model };
        var window = new Window { Content = view, Width = 800, Height = 600 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var toolbar = view.FindControl<WrapPanel>("CharacterToolbar");
            toolbar.Should().NotBeNull();
            var buttons = toolbar!.Children.OfType<Button>().ToArray();
            buttons.Select(AutomationProperties.GetName).Should().Equal("Back", "Forward", "New character");
            var list = view.FindControl<ListBox>("CharacterList")!;
            list.SelectedIndex = 0;
            list.SelectedIndex = 1;
            buttons[0].IsEnabled.Should().BeTrue();
            buttons[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            list.SelectedIndex.Should().Be(0);
            buttons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            list.SelectedIndex.Should().Be(1);
            buttons[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            view.FindControl<TextBox>("NewNameBox")!.IsFocused.Should().BeTrue();

            window.UpdateLayout();
            var tabs = view.GetVisualDescendants().OfType<TabControl>().Single();
            tabs.SelectedIndex.Should().Be(0);
            tabs.Items.OfType<TabItem>().Select(item => item.Header).Should().Equal("Properties", "References");
            var picker = view.FindControl<ColorPicker>("Picker")!;
            var preview = view.FindControl<Border>("ColourPreview")!;
            var apply = view.FindControl<Button>("ApplyButton")!;
            var revert = view.FindControl<Button>("RevertButton")!;
            var previewTop = preview.TranslatePoint(default, window)!.Value.Y;
            picker.TranslatePoint(new Point(0, picker.Bounds.Height), window)!.Value.Y.Should().BeLessThanOrEqualTo(previewTop);
            var previewBottom = previewTop + preview.Bounds.Height;
            apply.TranslatePoint(default, window)!.Value.Y.Should().BeGreaterThanOrEqualTo(previewBottom);
            revert.TranslatePoint(default, window)!.Value.Y.Should().BeGreaterThanOrEqualTo(previewBottom);

            tabs.SelectedIndex = 1;
            window.UpdateLayout();
            view.GetVisualDescendants().Should().NotContain(preview);
            view.GetVisualDescendants().OfType<Button>().Should().ContainSingle(button => AutomationProperties.GetName(button) == "Refresh references");
        }
        finally
        {
            window.Close();
        }
    }

    [Trait("Category", "Acceptance")]
    [AvaloniaFact]
    public async Task Adding_a_character_lists_it_and_editing_hex_updates_the_swatch()
    {
        using var theme = new CharacterWorkspaceTheme();
        var store = new FakeGamebookStore();
        var viewModel = CreateCharacters(store);
        var view = new CharactersView { DataContext = viewModel };
        var window = new Window { Content = view };
        window.Show();

        view.FindControl<TextBox>("NewNameBox")!.Text = "Ann";
        view.FindControl<Button>("AddButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await WaitUntilAsync(() => viewModel.Items.Count == 1);
        window.UpdateLayout();

        var list = view.FindControl<ListBox>("CharacterList")!;
        list.ItemCount.Should().Be(1);
        viewModel.Selected.Should().NotBeNull();

        view.FindControl<TextBox>("HexBox")!.Text = "#112233";

        viewModel.Selected!.SwatchBrush.Should().BeOfType<SolidColorBrush>()
            .Which.Color.Should().Be(Color.FromRgb(0x11, 0x22, 0x33));
        view.FindControl<NumericUpDown>("GreenBox")!.Value.Should().Be(0x22);
        store.Characters.Single().Color.Should().Be(NameColor.Default);

        view.FindControl<Button>("ApplyButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await WaitUntilAsync(() => !viewModel.Selected.IsColorPending);

        store.Characters.Single().Color.Should().Be(NameColor.FromRgb(0x11, 0x22, 0x33));
        window.Close();
    }

    private static void ResizeSidebar(Window window, double delta)
    {
        var splitter = window.GetVisualDescendants().OfType<GridSplitter>().Single();
        var point = splitter.TranslatePoint(new Point(splitter.Bounds.Width / 2, splitter.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseMove(point.WithX(point.X + delta));
        window.MouseUp(point.WithX(point.X + delta), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        for (var attempt = 0; attempt < 100 && !condition(); attempt++)
        {
            await Task.Delay(20, TestContext.Current.CancellationToken);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        condition().Should().BeTrue();
    }

    private static CharactersViewModel CreateCharacters(FakeGamebookStore store) =>
        new(new EditorAuthoringService(store, new FakeStartEntryStore()), new CharactersViewModelTests.RecordingDialogService());

    private static Gamebook.Editor.MainWindow CreateWindow(FakeGamebookStore store)
    {
        var editor = new EntryEditorViewModel(new EditorAuthoringService(store, new FakeStartEntryStore()), store);
        var characters = EditorTestSupport.CreateCharacters(editor);
        var viewModel = new MainWindowViewModel(store, editor, characters);
        var dialogs = new CharactersViewModelTests.RecordingDialogService();
        var confirmation = new NoopDraftConfirmationService();
        return new Gamebook.Editor.MainWindow(
            viewModel,
            dialogs,
            new Gamebook.Editor.UiOperationGuard(dialogs),
            new ImmediateWindowOperationLifetime(),
            Gamebook.Editor.EditorDatabaseSelectionWorkflow.CreateWindowFactory(new(), new()),
            confirmation,
            new EditorNavigationService(editor, confirmation));
    }

    private sealed class CharacterWorkspaceTheme : IDisposable
    {
        private readonly FluentTheme theme = new();

        public CharacterWorkspaceTheme() => Avalonia.Application.Current!.Styles.Add(theme);

        public void Dispose() => Avalonia.Application.Current!.Styles.Remove(theme);
    }

    private sealed class NoopDraftConfirmationService : IEditorDraftConfirmationService
    {
        public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) => Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, CancellationToken cancellationToken = default) =>
            Task.FromResult(UnsavedChangesDecision.Discard);
    }

    private sealed class ImmediateWindowOperationLifetime : IEditorWindowOperationLifetime
    {
        public CancellationToken OperationCancellationToken => CancellationToken.None;

        public bool IsShutdownRequested => false;

        public Task TrackAsync(Func<CancellationToken, Task> operation) => operation(CancellationToken.None);

        public Task ShutdownAsync() => Task.CompletedTask;
    }
}
