using Gamebook.Desktop;
using Gamebook.Editor;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;

namespace Gamebook.Desktop.Tests;

public sealed class DatabaseSelectionWorkflowTests
{
    [Fact]
    public async Task Reader_open_activates_a_valid_database()
    {
        var workflow = new ReaderDatabaseSelectionWorkflow(
            new ReaderPicker(@"C:\stories\reader.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResult>(
                new GamebookDatabaseValidationResult.Valid(@"C:\stories\reader.db")));
        var activeDatabase = @"C:\stories\current.db";

        await workflow.OpenAsync(
            (databasePath, _) =>
            {
                activeDatabase = databasePath;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(@"C:\stories\reader.db", activeDatabase);
    }

    [Fact]
    public async Task Reader_open_does_nothing_when_the_picker_is_cancelled()
    {
        var validationCalled = false;
        var workflow = new ReaderDatabaseSelectionWorkflow(
            new ReaderPicker(null),
            (_, _) =>
            {
                validationCalled = true;
                throw new Xunit.Sdk.XunitException("Validation should not run after cancellation.");
            });
        var activeDatabase = @"C:\stories\current.db";

        await workflow.OpenAsync(
            (databasePath, _) =>
            {
                activeDatabase = databasePath;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);

        Assert.False(validationCalled);
        Assert.Equal(@"C:\stories\current.db", activeDatabase);
    }

    [Fact]
    public async Task Reader_open_rejects_a_database_without_a_configured_start_and_retains_the_current_database()
    {
        var workflow = new ReaderDatabaseSelectionWorkflow(
            new ReaderPicker(@"C:\stories\empty.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResult>(
                new GamebookDatabaseValidationResult.Invalid(new ReaderDatabaseStartIsNotConfigured())));
        var activeDatabase = @"C:\stories\current.db";

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => workflow.OpenAsync(
                (databasePath, _) =>
                {
                    activeDatabase = databasePath;
                    return Task.CompletedTask;
                },
                TestContext.Current.CancellationToken));

        Assert.Equal("The selected database does not have a configured start entry.", exception.Message);
        Assert.Equal(@"C:\stories\current.db", activeDatabase);
    }

    [Fact]
    public async Task Editor_open_activates_a_schema_valid_empty_database()
    {
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: @"C:\stories\empty.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResult>(
                new GamebookDatabaseValidationResult.Valid(@"C:\stories\empty.db")),
            (_, _) => throw new Xunit.Sdk.XunitException("Creation should not run while opening."));
        var activeDatabase = @"C:\stories\current.db";

        await workflow.OpenAsync(
            hasUnsavedChanges: false,
            _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for a clean draft."),
            (databasePath, _) =>
            {
                activeDatabase = databasePath;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(@"C:\stories\empty.db", activeDatabase);
    }

    [Fact]
    public async Task Editor_open_does_nothing_when_the_picker_is_cancelled()
    {
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: null),
            (_, _) => throw new Xunit.Sdk.XunitException("Validation should not run after cancellation."),
            (_, _) => throw new Xunit.Sdk.XunitException("Creation should not run while opening."));
        var activeDatabase = @"C:\stories\current.db";

        await workflow.OpenAsync(
            hasUnsavedChanges: false,
            _ => throw new Xunit.Sdk.XunitException("Confirmation should not run after cancellation."),
            (databasePath, _) =>
            {
                activeDatabase = databasePath;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(@"C:\stories\current.db", activeDatabase);
    }

    [Fact]
    public async Task Editor_open_rejects_an_invalid_database_and_retains_the_current_database()
    {
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: @"C:\stories\invalid.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResult>(
                new GamebookDatabaseValidationResult.Invalid(
                    new GamebookDatabaseInvalidSchema(@"C:\stories\invalid.db"))),
            (_, _) => throw new Xunit.Sdk.XunitException("Creation should not run while opening."));
        var activeDatabase = @"C:\stories\current.db";

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => workflow.OpenAsync(
                hasUnsavedChanges: false,
                _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for an invalid database."),
                (databasePath, _) =>
                {
                    activeDatabase = databasePath;
                    return Task.CompletedTask;
                },
                TestContext.Current.CancellationToken));

        Assert.Equal(@"C:\stories\current.db", activeDatabase);
    }

    [Fact]
    public async Task Editor_open_keeps_the_current_database_when_discarding_a_dirty_draft_is_cancelled()
    {
        var confirmationRequested = false;
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: @"C:\stories\other.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResult>(
                new GamebookDatabaseValidationResult.Valid(@"C:\stories\other.db")),
            (_, _) => throw new Xunit.Sdk.XunitException("Creation should not run while opening."));
        var activeDatabase = @"C:\stories\current.db";

        await workflow.OpenAsync(
            hasUnsavedChanges: true,
            _ =>
            {
                confirmationRequested = true;
                return Task.FromResult(false);
            },
            (databasePath, _) =>
            {
                activeDatabase = databasePath;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);

        Assert.True(confirmationRequested);
        Assert.Equal(@"C:\stories\current.db", activeDatabase);
    }

    [Fact]
    public async Task Editor_new_rejects_an_existing_destination_with_an_actionable_message()
    {
        var databasePath = Path.Combine(
            AppContext.BaseDirectory,
            nameof(Editor_new_rejects_an_existing_destination_with_an_actionable_message),
            $"{Guid.NewGuid():N}.db");
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        await File.WriteAllTextAsync(databasePath, "do not overwrite", TestContext.Current.CancellationToken);

        try
        {
            var workflow = new EditorDatabaseSelectionWorkflow(
                new EditorPicker(newDatabasePath: databasePath),
                (_, _) => throw new Xunit.Sdk.XunitException("Validation should not run while creating."),
                (_, _) => throw new Xunit.Sdk.XunitException("Creation should not run for an existing destination."));
            var activeDatabase = @"C:\stories\current.db";

            var exception = await Assert.ThrowsAsync<InvalidOperationException>(
                () => workflow.NewAsync(
                    hasUnsavedChanges: false,
                    _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for an existing destination."),
                    (databasePath, _) =>
                    {
                        activeDatabase = databasePath;
                        return Task.CompletedTask;
                    },
                    TestContext.Current.CancellationToken));

            Assert.Equal(
                "A database already exists at the selected path. Choose another name.",
                exception.Message);
            Assert.Equal(@"C:\stories\current.db", activeDatabase);
            Assert.Equal("do not overwrite", await File.ReadAllTextAsync(databasePath, TestContext.Current.CancellationToken));
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(databasePath)!, recursive: true);
        }
    }

    [Fact]
    public async Task Editor_new_creates_and_activates_an_empty_database()
    {
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(newDatabasePath: @"C:\stories\new.db"),
            (_, _) => throw new Xunit.Sdk.XunitException("Validation should not run while creating."),
            (databasePath, _) => Task.FromResult<GamebookDatabaseCreationResult>(
                new GamebookDatabaseCreationResult.Created(databasePath)));
        var activeDatabase = @"C:\stories\current.db";

        await workflow.NewAsync(
            hasUnsavedChanges: false,
            _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for a clean draft."),
            (databasePath, _) =>
            {
                activeDatabase = databasePath;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);

        Assert.Equal(@"C:\stories\new.db", activeDatabase);
    }

    [Fact]
    public async Task Database_replacement_authorization_uses_one_discard_decision_and_can_be_revoked()
    {
        var store = new Editor.FakeGamebookStore();
        var editor = new EntryEditorViewModel(
            new Application.Authoring.EditorAuthoringService(
                store,
                new Editor.FakeStartEntryStore()),
            store);
        var viewModel = new MainWindowViewModel(store, editor);
        var confirmation = new ReplacementConfirmation(UnsavedChangesDecision.Discard);
        var navigation = new EditorNavigationService(editor, confirmation);
        var authorization = new EditorDatabaseReplacementCloseAuthorization(
            navigation,
            viewModel.SaveAsync);
        editor.NewEntry();
        editor.Prose = "Unsaved.";

        Assert.True(await authorization.AuthorizeAsync(
            owner: null,
            TestContext.Current.CancellationToken));
        Assert.True(authorization.IsAuthorized);
        Assert.Equal(1, confirmation.Calls);
        Assert.Empty(store.SavedEntries);

        authorization.Revoke();

        Assert.False(authorization.IsAuthorized);
    }

    private sealed class ReaderPicker(string? databasePath) : IDatabaseFilePicker
    {
        public Task<DatabaseFilePickerResult> PickExistingDatabaseAsync(string title, CancellationToken ct) =>
            Task.FromResult<DatabaseFilePickerResult>(
                databasePath is null
                    ? new DatabaseFilePickerResult.Cancelled()
                    : new DatabaseFilePickerResult.Selected(databasePath));

        public Task<DatabaseFilePickerResult> PickNewDatabaseAsync(string title, CancellationToken ct) =>
            throw new Xunit.Sdk.XunitException("Creating should not be available in the reader.");
    }

    private sealed class EditorPicker(
        string? existingDatabasePath = null,
        string? newDatabasePath = null) : IDatabaseFilePicker
    {
        public Task<DatabaseFilePickerResult> PickExistingDatabaseAsync(string title, CancellationToken ct) =>
            Task.FromResult<DatabaseFilePickerResult>(
                existingDatabasePath is null
                    ? new DatabaseFilePickerResult.Cancelled()
                    : new DatabaseFilePickerResult.Selected(existingDatabasePath));

        public Task<DatabaseFilePickerResult> PickNewDatabaseAsync(string title, CancellationToken ct) =>
            Task.FromResult<DatabaseFilePickerResult>(
                newDatabasePath is null
                    ? new DatabaseFilePickerResult.Cancelled()
                    : new DatabaseFilePickerResult.Selected(newDatabasePath));
    }

    private sealed class ReplacementConfirmation(params UnsavedChangesDecision[] decisions)
        : IEditorDraftConfirmationService
    {
        private readonly Queue<UnsavedChangesDecision> decisions = new(decisions);

        public int Calls { get; private set; }

        public Task<bool> ConfirmDiscardDraftAsync(Avalonia.Controls.Window? owner, CancellationToken ct) =>
            Task.FromResult(false);

        public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(
            Avalonia.Controls.Window? owner,
            CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(decisions.Dequeue());
        }
    }
}
