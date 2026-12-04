using FluentAssertions;
using Gamebook.Desktop.BookSelection;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Drafts;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.BookFiles.Validation;
using Gamebook.Infrastructure.BookFiles.Validation.Errors;
using Gamebook.UI.BookSelection;

namespace Gamebook.Desktop.Tests.Acceptance.BookSelection;

public sealed partial class DatabaseSelectionWorkflowTests
{
    [Fact]
    public async Task Reader_selection_returns_the_prepared_database()
    {
        var workflow = new ReaderDatabaseSelectionWorkflow(
            new ReaderPicker(@"C:\stories\reader.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResultBase>(
                new GamebookDatabaseValidationResultBase.Valid(@"C:\stories\reader.db")));
        var selected = await workflow.SelectAsync(cancellationToken: TestContext.Current.CancellationToken);

        selected.Match<string?>(path => path, () => null).Should().Be(@"C:\stories\reader.db");
    }

    [Fact]
    public async Task Reader_selection_returns_no_path_when_the_picker_is_cancelled()
    {
        var validationCalled = false;
        var workflow = new ReaderDatabaseSelectionWorkflow(
            new ReaderPicker(null),
            (_, _) =>
            {
                validationCalled = true;
                throw new Xunit.Sdk.XunitException("Validation should not run after cancellation.");
            });
        var selected = await workflow.SelectAsync(cancellationToken: TestContext.Current.CancellationToken);

        validationCalled.Should().BeFalse();
        selected.Match(_ => false, () => true).Should().BeTrue();
    }

    [Fact]
    public async Task Reader_selection_rejects_a_database_without_a_configured_start()
    {
        var workflow = new ReaderDatabaseSelectionWorkflow(
            new ReaderPicker(@"C:\stories\empty.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResultBase>(
                new GamebookDatabaseValidationResultBase.Invalid(new ReaderDatabaseStartIsNotConfigured())));
        await FluentActions.Awaiting(() => workflow.SelectAsync(cancellationToken: TestContext.Current.CancellationToken))
            .Should().ThrowExactlyAsync<InvalidOperationException>()
            .WithMessage("The selected database does not have a configured start entry.");
    }

    [Fact]
    public async Task Editor_open_activates_a_schema_valid_empty_database()
    {
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: @"C:\stories\empty.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResultBase>(
                new GamebookDatabaseValidationResultBase.Valid(@"C:\stories\empty.db")),
            (_, _) => throw new Xunit.Sdk.XunitException("Creation should not run while opening."));
        var activeDatabase = @"C:\stories\current.db";

        await workflow.OpenAsync(
            new EditorBookSwitch(
                DraftState.Clean,
                _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for a clean draft."),
                (databasePath, _) =>
                {
                    activeDatabase = databasePath;
                    return Task.CompletedTask;
                }),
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
            new EditorBookSwitch(
                DraftState.Clean,
                _ => throw new Xunit.Sdk.XunitException("Confirmation should not run after cancellation."),
                (databasePath, _) =>
                {
                    activeDatabase = databasePath;
                    return Task.CompletedTask;
                }),
            TestContext.Current.CancellationToken);

        activeDatabase.Should().Be(@"C:\stories\current.db");
    }

    [Fact]
    public async Task Editor_open_rejects_an_invalid_database_and_retains_the_current_database()
    {
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: @"C:\stories\invalid.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResultBase>(
                new GamebookDatabaseValidationResultBase.Invalid(
                    new GamebookDatabaseInvalidSchema(@"C:\stories\invalid.db"))),
            (_, _) => throw new Xunit.Sdk.XunitException("Creation should not run while opening."));
        var activeDatabase = @"C:\stories\current.db";

        await FluentActions.Awaiting(() => workflow.OpenAsync(
                new EditorBookSwitch(
                    DraftState.Clean,
                    _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for an invalid database."),
                    (databasePath, _) =>
                    {
                        activeDatabase = databasePath;
                        return Task.CompletedTask;
                    }),
                TestContext.Current.CancellationToken)).Should().ThrowExactlyAsync<InvalidOperationException>();

        activeDatabase.Should().Be(@"C:\stories\current.db");
    }

    [Fact]
    public async Task Editor_open_keeps_the_current_database_when_discarding_a_dirty_draft_is_cancelled()
    {
        var confirmationRequested = false;
        var workflow = new EditorDatabaseSelectionWorkflow(
            new EditorPicker(existingDatabasePath: @"C:\stories\other.db"),
            (_, _) => Task.FromResult<GamebookDatabaseValidationResultBase>(
                new GamebookDatabaseValidationResultBase.Valid(@"C:\stories\other.db")),
            (_, _) => throw new Xunit.Sdk.XunitException("Creation should not run while opening."));
        var activeDatabase = @"C:\stories\current.db";

        await workflow.OpenAsync(
            new EditorBookSwitch(
                DraftState.Unsaved,
                _ =>
                {
                    confirmationRequested = true;
                    return Task.FromResult(false);
                },
                (databasePath, _) =>
                {
                    activeDatabase = databasePath;
                    return Task.CompletedTask;
                }),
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
                    new EditorBookSwitch(
                        DraftState.Clean,
                        _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for an existing destination."),
                        (databasePath, _) =>
                        {
                            activeDatabase = databasePath;
                            return Task.CompletedTask;
                        }),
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
            (databasePath, _) => Task.FromResult<GamebookDatabaseCreationResultBase>(
                new GamebookDatabaseCreationResultBase.Created(databasePath)));
        var activeDatabase = @"C:\stories\current.db";

        await workflow.NewAsync(
            new EditorBookSwitch(
                DraftState.Clean,
                _ => throw new Xunit.Sdk.XunitException("Confirmation should not run for a clean draft."),
                (databasePath, _) =>
                {
                    activeDatabase = databasePath;
                    return Task.CompletedTask;
                }),
            TestContext.Current.CancellationToken);

        activeDatabase.Should().Be(@"C:\stories\new.db");
    }

    private sealed class ReaderPicker(string? databasePath) : IDatabaseFilePicker
    {
        public Task<DatabaseFilePickerResultBase> PickExistingDatabaseAsync(string title, string? suggestedDirectory = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<DatabaseFilePickerResultBase>(
                databasePath is null
                    ? new DatabaseFilePickerResultBase.Cancelled()
                    : new DatabaseFilePickerResultBase.Selected(databasePath));

        public Task<DatabaseFilePickerResultBase> PickNewDatabaseAsync(string title, CancellationToken cancellationToken = default) =>
            throw new Xunit.Sdk.XunitException("Creating should not be available in the reader.");
    }

    private sealed class EditorPicker(
        string? existingDatabasePath = null,
        string? newDatabasePath = null) : IDatabaseFilePicker
    {
        public Task<DatabaseFilePickerResultBase> PickExistingDatabaseAsync(string title, string? suggestedDirectory = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<DatabaseFilePickerResultBase>(
                existingDatabasePath is null
                    ? new DatabaseFilePickerResultBase.Cancelled()
                    : new DatabaseFilePickerResultBase.Selected(existingDatabasePath));

        public Task<DatabaseFilePickerResultBase> PickNewDatabaseAsync(string title, CancellationToken cancellationToken = default) =>
            Task.FromResult<DatabaseFilePickerResultBase>(
                newDatabasePath is null
                    ? new DatabaseFilePickerResultBase.Cancelled()
                    : new DatabaseFilePickerResultBase.Selected(newDatabasePath));
    }
}
