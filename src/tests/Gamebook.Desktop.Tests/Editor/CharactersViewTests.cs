using AutoFixture;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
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
    [AvaloniaFact]
    public async Task Invalid_hex_can_be_reverted_without_changing_the_saved_colour()
    {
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

    [AvaloniaFact]
    public void Main_window_has_Entries_and_Characters_tabs()
    {
        var window = CreateWindow(new FakeGamebookStore());

        window.GetLogicalDescendants().OfType<TabItem>().Select(tab => tab.Header)
            .Should().Equal("Entries", "Characters");
        window.GetLogicalDescendants().OfType<CharactersView>().Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task Adding_a_character_lists_it_and_editing_hex_updates_the_swatch()
    {
        var store = new FakeGamebookStore();
        var viewModel = CreateCharacters(store);
        var view = new CharactersView { DataContext = viewModel };
        var window = new Window { Content = view };
        window.Show();

        view.FindControl<TextBox>("NewNameBox")!.Text = "Ann";
        view.FindControl<Button>("AddButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await WaitUntilAsync(() => viewModel.Items.Count == 1);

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
            new GamebookDatabaseUpgradeService(),
            new GamebookDatabaseCreator(),
            confirmation,
            new EditorNavigationService(editor, confirmation));
    }

    private sealed class NoopDraftConfirmationService : IEditorDraftConfirmationService
    {
        public Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken ct) => Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, CancellationToken ct) =>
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
