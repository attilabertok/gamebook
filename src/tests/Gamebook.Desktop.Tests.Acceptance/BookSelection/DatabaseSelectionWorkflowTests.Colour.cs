using AutoFixture;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.BookSelection;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Domain.Characters;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Workspace;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.UI.Windowing;

namespace Gamebook.Desktop.Tests.Acceptance.BookSelection;

[Collection(nameof(AvaloniaTestCollection))]
public sealed partial class DatabaseSelectionWorkflowTests
{
    public enum BookSelection
    {
        Open,
        New,
        ActiveAlias,
    }

    [AvaloniaTheory]
    [InlineData(BookSelection.Open, 1)]
    [InlineData(BookSelection.New, 1)]
    [InlineData(BookSelection.ActiveAlias, 0)]
    public async Task Editor_book_selection_keeps_the_window_and_its_pending_colour_when_discard_is_declined(BookSelection selection, int expectedPrompts)
    {
        using var book = new SelectedBook();
        await book.CreateAsync(SelectedBookDatabase.InitialMigration);
        File.Copy(book.CandidatePath, book.ActivePath);
        var newPath = Path.ChangeExtension(book.ActivePath, ".new.db");
        var alias = Path.Combine(Path.GetDirectoryName(book.ActivePath)!, ".", Path.GetFileName(book.ActivePath));
        var picker = new EditorPicker(selection == BookSelection.ActiveAlias ? alias : book.CandidatePath, newPath);
        var workflow = new EditorDatabaseSelectionWorkflow(picker, new GamebookDatabaseUpgradeService(), new GamebookDatabaseCreator());
        var dialogs = new DeclineColourDiscard();
        var fixture = new EditorFixture(dialogs: dialogs);
        fixture.Inject(new EditorSessionContext(book.ActivePath));
        fixture.Store.Characters.Add(fixture.Create<Character>());
        var model = fixture.Create<MainWindowViewModel>();
        using var lifetime = new WindowOperationLifetime();
        var window = new MainWindow(model, dialogs, new UiOperationGuard(dialogs), lifetime, _ => workflow, new EditorDraftConfirmationService());
        var activated = new List<string>();
        window.SetDatabaseSwitcher((path, _) =>
        {
            activated.Add(path);
            return Task.CompletedTask;
        });

        await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
        window.Show();
        try
        {
            await model.Characters.RefreshAsync(TestContext.Current.CancellationToken);
            var character = model.Characters.Items.Single();
            model.Characters.Selected = character;
            character.ColorEditor.Hex = fixture.Create<NameColor>().Hex;
            model.EntryEditor.IsDirty.Should().BeFalse();

            var file = window.GetLogicalDescendants().OfType<Menu>().Single().Items.OfType<MenuItem>().Single(item => Equals(item.Header, "_File"));
            var menuItem = selection == BookSelection.New ? "New book…" : "Open book…";
            file.Items.OfType<MenuItem>().Single(item => Equals(item.Header, menuItem)).RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            Dispatcher.UIThread.RunJobs();

            dialogs.Owners.Should().Equal(Enumerable.Repeat<Window?>(window, expectedPrompts));
            dialogs.Errors.Should().BeEmpty();
            window.IsVisible.Should().BeTrue();
            activated.Should().BeEmpty();
            character.HasPendingColour.Should().BeTrue();
            book.Backups().Should().BeEmpty();
            File.Exists(newPath).Should().BeFalse();
        }
        finally
        {
            model.Characters.Selected?.Revert();
            window.Close();
        }
    }

    [Fact]
    public async Task Cancelling_an_open_after_discard_confirmation_skips_preparation_and_activation()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: "other.db"),
            (_, _) => throw new Xunit.Sdk.XunitException("Cancellation must leave the destination untouched."),
            (_, _) => throw new Xunit.Sdk.XunitException("Opening must not create a book."));
        var attempt = new EditorBookSwitch(
            DraftState.Unsaved,
            _ =>
            {
                cancellation.Cancel();
                return Task.FromResult(true);
            },
            RejectActivation);

        var error = await FluentActions.Awaiting(() => workflow.OpenAsync(attempt, cancellation.Token))
            .Should().ThrowExactlyAsync<OperationCanceledException>();

        error.Which.CancellationToken.Should().Be(cancellation.Token);
    }

    private sealed class DeclineColourDiscard : IDialogService
    {
        public List<Window?> Owners { get; } = [];

        public List<string> Errors { get; } = [];

        public Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken cancellationToken = default)
        {
            Owners.Add(owner);
            return Task.FromResult(UnsavedChangesDecision.Cancel);
        }

        public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default)
        {
            Errors.Add(message);
            return Task.CompletedTask;
        }
    }
}
