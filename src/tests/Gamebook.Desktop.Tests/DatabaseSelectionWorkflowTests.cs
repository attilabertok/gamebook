using AutoFixture;
using FluentAssertions;
using Gamebook.Domain;
using Gamebook.Editor;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;

namespace Gamebook.Desktop.Tests;

public sealed partial class DatabaseSelectionWorkflowTests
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

        activeDatabase.Should().Be(@"C:\stories\reader.db");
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

        validationCalled.Should().BeFalse();
        activeDatabase.Should().Be(@"C:\stories\current.db");
    }

    [Fact]
    public async Task Reader_open_rejects_a_database_without_a_configured_start_and_retains_the_current_database()
    {
        var workflow = new ReaderDatabaseSelectionWorkflow(
            new ReaderPicker(@"C:\stories\empty.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResult>(
                new GamebookDatabaseValidationResult.Invalid(new ReaderDatabaseStartIsNotConfigured())));
        var activeDatabase = @"C:\stories\current.db";

        var exception = (await FluentActions.Awaiting(() => workflow.OpenAsync(
                (databasePath, _) =>
                {
                    activeDatabase = databasePath;
                    return Task.CompletedTask;
                },
                TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>()).Which;

        exception.Message.Should().Be("The selected database does not have a configured start entry.");
        activeDatabase.Should().Be(@"C:\stories\current.db");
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

        activeDatabase.Should().Be(@"C:\stories\empty.db");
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

        activeDatabase.Should().Be(@"C:\stories\current.db");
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

        await FluentActions.Awaiting(() => workflow.OpenAsync(
                hasUnsavedChanges: false,
                _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for an invalid database."),
                (databasePath, _) =>
                {
                    activeDatabase = databasePath;
                    return Task.CompletedTask;
                },
                TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>();

        activeDatabase.Should().Be(@"C:\stories\current.db");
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

        confirmationRequested.Should().BeTrue();
        activeDatabase.Should().Be(@"C:\stories\current.db");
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

            var exception = (await FluentActions.Awaiting(() => workflow.NewAsync(
                    hasUnsavedChanges: false,
                    _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for an existing destination."),
                    (databasePath, _) =>
                    {
                        activeDatabase = databasePath;
                        return Task.CompletedTask;
                    },
                    TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>()).Which;

            exception.Message.Should().Be("A database already exists at the selected path. Choose another name.");
            activeDatabase.Should().Be(@"C:\stories\current.db");
            (await File.ReadAllTextAsync(databasePath, TestContext.Current.CancellationToken)).Should().Be("do not overwrite");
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

        activeDatabase.Should().Be(@"C:\stories\new.db");
    }

    [Theory]
    [InlineData(UnsavedChangesDecision.Save, 1)]
    [InlineData(UnsavedChangesDecision.Discard, 0)]
    public async Task Database_replacement_authorization_honors_the_draft_decision(UnsavedChangesDecision decision, int expectedWrites)
    {
        var fixture = new Editor.EditorFixture();
        var viewModel = fixture.Create<MainWindowViewModel>();
        var draft = fixture.Create<Entry>();
        var confirmation = new ReplacementConfirmation(decision);
        var navigation = new EditorNavigationService(viewModel.EntryEditor, confirmation);
        var authorization = new EditorDatabaseReplacementCloseAuthorization(
            navigation,
            viewModel.SaveAsync);
        viewModel.NewEntry(EntryCreationContext.From(draft.Id));
        viewModel.EntryEditor.Code = draft.Id.Code.Value;
        viewModel.EntryEditor.Prose = draft.Paragraphs.Single().Text;

        (await authorization.AuthorizeAsync(
            owner: null,
            TestContext.Current.CancellationToken)).Should().BeTrue();
        authorization.IsAuthorized.Should().BeTrue();
        confirmation.Calls.Should().Be(1);
        fixture.Store.SavedEntries.Should().HaveCount(expectedWrites);

        authorization.Revoke();

        authorization.IsAuthorized.Should().BeFalse();
    }

    private sealed class ReaderPicker(string? databasePath) : IDatabaseFilePicker
    {
        public Task<DatabaseFilePickerResult> PickExistingDatabaseAsync(string title, CancellationToken ct, string? suggestedDirectory = null) =>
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
        public Task<DatabaseFilePickerResult> PickExistingDatabaseAsync(string title, CancellationToken ct, string? suggestedDirectory = null) =>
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
