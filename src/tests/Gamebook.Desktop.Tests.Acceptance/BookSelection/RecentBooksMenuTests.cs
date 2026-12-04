using AutoFixture;
using AutoFixture.Kernel;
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
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.Testing.Common;
using Gamebook.UI.Windowing;
using EditorModel = Gamebook.Editor.Workspace.MainWindowViewModel;
using EditorWindow = Gamebook.Editor.Workspace.MainWindow;

namespace Gamebook.Desktop.Tests.Acceptance.BookSelection;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class RecentBooksMenuTests
{
    [AvaloniaFact]
    public async Task Reader_file_menu_and_shortcut_share_open_availability_while_navigating()
    {
        var data = new GamebookFixture();
        var branch = data.Create<Entry>();
        var opening = data.Create<Entry>() with { Choices = [new Choice(data.Data.Lorem.Sentence(), branch.Id)] };
        using var fixture = new ReaderFixture(opening, branch);
        fixture.Source.WithDelayedEntry(branch.Id);
        fixture.Store.SetPersistedStart(opening.Id);
        var window = fixture.CreateWindow();
        var actions = new List<ReaderActionKind>();
        window.Actions.NavigationStarted += action => actions.Add(action.Kind);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.Show();
            var file = FileMenu(window);
            file.Open();
            var open = Item(file, "Open book…");
            open.Command.Should().BeSameAs(window.Commands.OpenBook);
            var recent = Item(file, "Recent books");
            AssertEmpty(recent);
            file.Close();

            var navigating = window.Actions.FollowChoiceAsync(opening.Choices.Single());
            await fixture.Source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);
            file.Open();
            open.IsEffectivelyEnabled.Should().BeFalse();
            recent.IsEffectivelyEnabled.Should().BeFalse();
            file.Close();
            PressControlO(window);
            actions.Should().NotContain(ReaderActionKind.OpenBook);
            fixture.Source.ReleaseDelayedEntry(branch.Id);
            await navigating;
            PressControlO(window);
            actions.Should().ContainSingle(kind => kind == ReaderActionKind.OpenBook);
        }
        finally
        {
            fixture.Source.ReleaseDelayedEntry(branch.Id);
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Editor_file_menu_retains_open_and_new_and_disables_recent_books_while_editing_is_locked()
    {
        var fixture = new EditorFixture();
        var model = fixture.Create<EditorModel>();
        var window = new EditorWindow(model, fixture.Create<IDialogService>());
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.Show();
            var file = FileMenu(window);
            file.Open();
            Item(file, "Open book…").InputGesture.Should().Be(new KeyGesture(Key.O, KeyModifiers.Control));
            Item(file, "New book…").Should().NotBeNull();
            var recent = Item(file, "Recent books");
            AssertEmpty(recent);
            using (model.EntryEditor.DisableEditing())
            {
                recent.IsEffectivelyEnabled.Should().BeFalse();
            }

            recent.IsEffectivelyEnabled.Should().BeTrue();
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public void Both_windows_refresh_their_own_history_and_route_missing_books_to_the_open_error()
    {
        var data = new GamebookFixture();
        var fileName = $"a_b-{data.Data.System.FileName("db")}";
        var paths = data.CreateMany<Guid>(5).Select(folder => Path.Combine(Path.GetTempPath(), folder.ToString(), fileName)).ToArray();
        var readerStore = new MenuStore();
        var editorStore = new MenuStore();
        using var reader = new ReaderFixture();
        reader.Inject(new RecentBookHistory(readerStore));
        var readerWindow = reader.CreateWindow();
        var editorErrors = new MenuDialogs();
        var editor = new EditorFixture(dialogs: editorErrors);
        var model = editor.Create<EditorModel>();
        using var lifetime = new WindowOperationLifetime();
        editor.Inject(model);
        editor.Inject<IWindowOperationLifetime>(lifetime);
        editor.Inject<IEditorDraftConfirmationService>(new EditorDraftConfirmationService());
        editor.Inject(new RecentBookHistory(editorStore));
        editor.Customize<EditorWindow>(composer => composer.FromFactory(new MethodInvoker(new GreedyConstructorQuery())).OmitAutoProperties());
        var editorWindow = editor.Create<EditorWindow>();
        try
        {
            var readerMenu = Item(FileMenu(readerWindow), "Recent books");
            var editorMenu = Item(FileMenu(editorWindow), "Recent books");
            AssertEmpty(readerMenu);
            AssertEmpty(editorMenu);

            readerStore.Paths = paths;
            AssertEmpty(editorMenu);
            readerMenu.Open();
            var entries = readerMenu.Items.OfType<MenuItem>().ToArray();
            entries.Select(ToolTip.GetTip).Should().Equal(paths);
            foreach (var (entry, path) in entries.Zip(paths))
            {
                AutomationProperties.GetName(entry).Should().Contain(path);
            }

            entries[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            reader.Errors.Should().ContainSingle().Which.Should().Contain("no longer exists");

            editorStore.Paths = [paths[^1]];
            editorMenu.Open();
            var editorItem = editorMenu.Items.OfType<MenuItem>().Should().ContainSingle().Which;
            ToolTip.GetTip(editorItem).Should().Be(paths[^1]);
            using (model.EntryEditor.DisableEditing())
            {
                editorItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                editorErrors.Messages.Should().BeEmpty();
            }

            editorItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            editorErrors.Messages.Should().ContainSingle().Which.Should().Contain("no longer exists");
            readerMenu.Close();
            readerMenu.Open();
            readerMenu.Items.OfType<MenuItem>().Select(ToolTip.GetTip).Should().Equal(paths);
        }
        finally
        {
            readerWindow.Close();
            editorWindow.Close();
        }
    }

    private static MenuItem FileMenu(Window window) =>
        window.GetLogicalDescendants().OfType<Menu>().Should().ContainSingle().Which
            .Items.OfType<MenuItem>().Should().ContainSingle(item => Equals(item.Header, "_File")).Which;

    private static MenuItem Item(MenuItem parent, string header) =>
        parent.Items.OfType<MenuItem>().Should().ContainSingle(item => Equals(item.Header, header)).Which;

    private static void AssertEmpty(MenuItem recent)
    {
        recent.Open();
        var empty = recent.Items.OfType<MenuItem>().Should().ContainSingle().Which;
        empty.Header.Should().Be("No recent books");
        empty.IsEnabled.Should().BeFalse();
        recent.Close();
    }

    private static void PressControlO(Window window)
    {
        window.KeyPress(Key.O, RawInputModifiers.Control, PhysicalKey.O, null);
        window.KeyRelease(Key.O, RawInputModifiers.Control, PhysicalKey.O, null);
    }

    private sealed class MenuStore : IRecentBookStore
    {
        public IReadOnlyList<string> Paths { get; set; } = [];

        public IReadOnlyList<string> Load() => Paths;

        public void Record(string databasePath) => throw new InvalidOperationException("A failed open must retain history.");
    }

    private sealed class MenuDialogs : IDialogService
    {
        public List<string> Messages { get; } = [];

        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
