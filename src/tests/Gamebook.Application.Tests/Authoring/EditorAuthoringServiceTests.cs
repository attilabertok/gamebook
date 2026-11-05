using System.Collections.Immutable;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Xunit.Sdk;

namespace Gamebook.Application.Tests.Authoring;

public sealed class EditorAuthoringServiceTests
{
    public static TheoryData<ReaderError> StartStoreReaderErrors =>
    [
        new EntryNotFound(CreateEntryId("9Z")),
        new DatabaseFailure("start-store failed")
    ];

    [Fact]
    public async Task SaveEntryAsync_ValidDraftPersistsBuiltEntryAndAllowsSelfTarget()
    {
        var operationLog = new List<string>();
        var externalTarget = CreateEntryId("4B");
        var store = new FakeGamebookStore(operationLog)
            .WithExistingEntry(externalTarget);
        var service = new EditorAuthoringService(store, new FakeStartEntryStore(operationLog));
        var command = CreateCommand(
            code: "4A",
            text: "Lantern light flickered.\n\nDust swirled near the door.",
            choices:
            [
                new SaveChoiceCommand("Wait", CreateEntryId("4A")),
                new SaveChoiceCommand("Open the door", externalTarget),
            ]);

        var savedEntry = AssertSuccess(
            await service.SaveEntryAsync(command, TestContext.Current.CancellationToken));

        savedEntry.Id.Should().Be(CreateEntryId("4A"));
        savedEntry.Paragraphs.Select(paragraph => paragraph.Text).ToArray().Should().Equal(["Lantern light flickered.", "Dust swirled near the door."]);
        savedEntry.Choices.Select(choice => choice.Text).ToArray().Should().Equal(["Wait", "Open the door"]);
        savedEntry.Choices.Select(choice => choice.Target).ToArray().Should().Equal([CreateEntryId("4A"), externalTarget]);
        store.SaveRequests.Should().ContainSingle().Which.Should().Be(savedEntry);
        store.CreateRequests.Should().BeEmpty();
        operationLog.Should().Equal(["save-entry:1/2/3/4A"]);
    }

    [Fact]
    public async Task SaveEntryAsync_InvalidDraftDoesNotPersistOrCheckTargets()
    {
        var store = new FakeGamebookStore();
        var service = new EditorAuthoringService(store, new FakeStartEntryStore());
        var command = CreateCommand(
            chapter: " ",
            choices: [new SaveChoiceCommand("Open the door", CreateEntryId("4B"))]);

        var error = AssertFailure(
            await service.SaveEntryAsync(command, TestContext.Current.CancellationToken));

        error.Should().BeOfType<InvalidEntryDraft>();
        store.SaveRequests.Should().BeEmpty();
        store.CreateRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task SaveEntryAsync_MissingTargetReturnsEntryDoesNotExistFromAtomicSaveWithoutPersisting()
    {
        var missingTarget = CreateEntryId("9Z");
        var store = new FakeGamebookStore();
        var service = new EditorAuthoringService(store, new FakeStartEntryStore());
        var command = CreateCommand(
            choices: [new SaveChoiceCommand("Open the hatch", missingTarget)]);

        var error = AssertFailure(
            await service.SaveEntryAsync(command, TestContext.Current.CancellationToken));

        var missing = error.Should().BeOfType<EntryDoesNotExist>().Which;
        missing.Id.Should().Be(missingTarget);
        store.SaveRequests.Should().ContainSingle();
        store.ContainsEntry(CreateEntryId("4A")).Should().BeFalse();
    }

    [Fact]
    public async Task CreatePlaceholderAsync_PersistsValidEmptyEntry()
    {
        var placeholderId = CreateEntryId("7C");
        var operationLog = new List<string>();
        var store = new FakeGamebookStore(operationLog);
        var service = new EditorAuthoringService(store, new FakeStartEntryStore());

        var placeholder = AssertSuccess(
            await service.CreatePlaceholderAsync(placeholderId, TestContext.Current.CancellationToken));

        placeholder.Id.Should().Be(placeholderId);
        placeholder.Paragraphs.Should().BeEmpty();
        placeholder.Choices.Should().BeEmpty();
        store.CreateRequests.Should().ContainSingle().Which.Should().Be(placeholder);
        store.SaveRequests.Should().BeEmpty();
        operationLog.Should().Equal(["create-entry:1/2/3/7C"]);
    }

    [Fact]
    public async Task CreatePlaceholderAsync_InvalidPlaceholderMetadataDoesNotPersist()
    {
        var placeholderId = new EntryId(
            new ActId(" "),
            new ChapterId("2"),
            new SceneId("3"),
            new EntryCode("7C"));
        var store = new FakeGamebookStore();
        var service = new EditorAuthoringService(store, new FakeStartEntryStore());

        var error = AssertFailure(
            await service.CreatePlaceholderAsync(placeholderId, TestContext.Current.CancellationToken));

        error.Should().BeOfType<InvalidEntryDraft>();
        store.CreateRequests.Should().BeEmpty();
        store.SaveRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task CreatePlaceholderAsync_WhenEntryAlreadyExists_ReturnsConflictWithoutModifyingExistingEntry()
    {
        var placeholderId = CreateEntryId("7C");
        var existingEntry = CreateEntry(
            "7C",
            paragraphs: [new Paragraph("Existing prose."), new Paragraph("Existing details.")],
            choices: [CreateChoice("Keep exploring", "7D")]);
        var store = new FakeGamebookStore()
            .WithEntries(existingEntry, CreateEntry("7D"));
        var service = new EditorAuthoringService(store, new FakeStartEntryStore());

        var error = AssertFailure(
            await service.CreatePlaceholderAsync(placeholderId, TestContext.Current.CancellationToken));

        var conflict = error.Should().BeOfType<EntryAlreadyExists>().Which;
        conflict.Id.Should().Be(placeholderId);
        store.CreateRequests.Should().ContainSingle();
        store.SaveRequests.Should().BeEmpty();
        AssertSuccess(await store.LoadEntry(placeholderId, TestContext.Current.CancellationToken)).Should().Be(existingEntry);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenInboundReferencesExist_ReturnsStructuredFailureFromAtomicDelete()
    {
        var operationLog = new List<string>();
        var targetId = CreateEntryId("4A");
        var references = ImmutableArray.Create(
            new EntryReference(CreateEntryId("3B"), "Enter the library"),
            new EntryReference(CreateEntryId("5C"), "Go back downstairs"));
        var store = new FakeGamebookStore(operationLog)
            .WithEntries(CreateEntry("4A"))
            .WithInboundReferences(targetId, references);
        var startStore = new FakeStartEntryStore(operationLog);
        var service = new EditorAuthoringService(store, startStore);

        var error = AssertFailure(
            await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

        var blocked = error.Should().BeOfType<EntryHasInboundReferences>().Which;
        blocked.Id.Should().Be(targetId);
        blocked.References.Should().Equal(references);
        var request = store.DeleteRequests.Should().ContainSingle().Which;
        request.Id.Should().Be(targetId);
        startStore.LoadCallCount.Should().Be(0);
        store.ContainsEntry(targetId).Should().BeTrue();
        operationLog.Should().Equal(["delete-entry:1/2/3/4A"]);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenEntryBecomesConfiguredStartAtAtomicDelete_ReturnsSpecificFailureAndRetainsTarget()
    {
        var operationLog = new List<string>();
        var targetId = CreateEntryId("4A");
        var store = new FakeGamebookStore(operationLog)
            .WithEntries(CreateEntry("4A"))
            .WithConfiguredStartAtDelete(targetId);
        var startStore = new FakeStartEntryStore(operationLog)
            .WithLoadedStart(Option<EntryId>.None());
        var service = new EditorAuthoringService(store, startStore);

        var error = AssertFailure(
            await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

        var configuredStart = error.Should().BeOfType<EntryIsConfiguredStart>().Which;
        configuredStart.Id.Should().Be(targetId);
        var request = store.DeleteRequests.Should().ContainSingle().Which;
        request.Id.Should().Be(targetId);
        store.ContainsEntry(targetId).Should().BeTrue();
        startStore.LoadCallCount.Should().Be(0);
        operationLog.Should().Equal(["delete-entry:1/2/3/4A"]);
    }

    [Fact]
    public async Task DeleteEntryAsync_UnreferencedNonStartEntry_IsDeleted()
    {
        var operationLog = new List<string>();
        var targetId = CreateEntryId("4A");
        var store = new FakeGamebookStore(operationLog)
            .WithEntries(CreateEntry("4A"));
        var startStore = new FakeStartEntryStore(operationLog);
        var service = new EditorAuthoringService(store, startStore);

        var deleted = AssertSuccess(
            await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

        deleted.Should().Be(Unit.Value);
        var request = store.DeleteRequests.Should().ContainSingle().Which;
        request.Id.Should().Be(targetId);
        startStore.LoadCallCount.Should().Be(0);
        store.ContainsEntry(targetId).Should().BeFalse();
        operationLog.Should().Equal(["delete-entry:1/2/3/4A"]);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenStartStoreWouldFail_StillUsesAtomicStoreDelete()
    {
        var targetId = CreateEntryId("4A");
        var store = new FakeGamebookStore()
            .WithEntries(CreateEntry("4A"));
        var startStore = new FakeStartEntryStore()
            .WithLoadFailure(new DatabaseFailure("delete should not read start store"));
        var service = new EditorAuthoringService(store, startStore);

        var deleted = AssertSuccess(
            await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

        deleted.Should().Be(Unit.Value);
        startStore.LoadCallCount.Should().Be(0);
        store.DeleteRequests.Should().ContainSingle();
        store.ContainsEntry(targetId).Should().BeFalse();
    }

    [Theory]
    [MemberData(nameof(StartStoreReaderErrors))]
    public async Task ValidateGamebookAsync_StartStoreSaveFailure_IsMappedToEditorError(ReaderError readerError)
    {
        var store = new FakeGamebookStore()
            .WithEntries(CreateEntry("1"), CreateEntry("2"));
        var startStore = new FakeStartEntryStore()
            .WithLoadedStart(Option<EntryId>.None())
            .WithSaveFailure(readerError);
        var service = new EditorAuthoringService(store, startStore);

        var error = AssertFailure(
            await service.ValidateGamebookAsync(
                Option<EntryId>.Some(CreateEntryId("1")),
                TestContext.Current.CancellationToken));

        AssertMappedReaderError(readerError, error);
        store.LoadEntriesCallCount.Should().Be(0);
    }

    [Fact]
    public async Task ValidateGamebookAsync_UsesPersistedStartWhenPresent()
    {
        var store = new FakeGamebookStore()
            .WithEntries(
                CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                CreateEntry("2"));
        var startStore = new FakeStartEntryStore()
            .WithLoadedStart(Option<EntryId>.Some(CreateEntryId("2")));
        var service = new EditorAuthoringService(store, startStore);

        var issues = AssertSuccess(
            await service.ValidateGamebookAsync(
                Option<EntryId>.Some(CreateEntryId("1")),
                TestContext.Current.CancellationToken));

        AssertIssue(issues, ValidationSeverity.Warning, "unreachable-entry", "1");
        AssertIssue(issues, ValidationSeverity.Warning, "no-inbound-reference", "1");
        AssertIssue(issues, ValidationSeverity.Info, "ending", "2");
        startStore.SaveRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task ValidateGamebookAsync_WhenNoStartConfiguredAndNoSelection_ReturnsSelectionRequired()
    {
        var store = new FakeGamebookStore()
            .WithEntries(CreateEntry("1"));
        var startStore = new FakeStartEntryStore()
            .WithLoadedStart(Option<EntryId>.None());
        var service = new EditorAuthoringService(store, startStore);

        var error = AssertFailure(
            await service.ValidateGamebookAsync(
                Option<EntryId>.None(),
                TestContext.Current.CancellationToken));

        error.Should().BeOfType<StartEntrySelectionRequired>();
        store.LoadEntriesCallCount.Should().Be(0);
        startStore.SaveRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task ValidateGamebookAsync_WhenNoStartConfigured_PersistsSelectedStartBeforeValidation()
    {
        var operationLog = new List<string>();
        var selectedStart = CreateEntryId("1");
        var store = new FakeGamebookStore(operationLog)
            .WithEntries(
                CreateEntry("1", choices: [CreateChoice("To 2", "2")]),
                CreateEntry("2"));
        var startStore = new FakeStartEntryStore(operationLog)
            .WithLoadedStart(Option<EntryId>.None());
        var service = new EditorAuthoringService(store, startStore);

        var issues = AssertSuccess(
            await service.ValidateGamebookAsync(
                Option<EntryId>.Some(selectedStart),
                TestContext.Current.CancellationToken));

        operationLog.Should().Equal(["load-start", "save-start:1/2/3/1", "load-entries"]);
        AssertOptionSome(startStore.SaveRequests.Single(), selectedStart);
        var ending = issues.Should().ContainSingle().Which;
        ending.Severity.Should().Be(ValidationSeverity.Info);
        ending.Code.Should().Be("ending");
        ending.EntryId!.Value.Code.Value.Should().Be("2");
    }

    [Fact]
    public async Task DeleteEntryAsync_PropagatesCancellationTokenToAtomicDelete()
    {
        using var cancellation = new CancellationTokenSource();
        var targetId = CreateEntryId("4A");
        var store = new FakeGamebookStore()
            .WithEntries(CreateEntry("4A"));
        var startStore = new FakeStartEntryStore()
            .WithLoadFailure(new DatabaseFailure("delete should not read start store"));
        var service = new EditorAuthoringService(store, startStore);

        var deleted = AssertSuccess(await service.DeleteEntryAsync(targetId, cancellation.Token));

        deleted.Should().Be(Unit.Value);
        startStore.LoadCancellationTokens.Should().BeEmpty();
        var request = store.DeleteRequests.Should().ContainSingle().Which;
        request.CancellationToken.Should().Be(cancellation.Token);
    }

    [Fact]
    public async Task ValidateGamebookAsync_WarnsAboutSpeakersWithoutCharacters()
    {
        var store = new FakeGamebookStore()
            .WithEntries(CreateEntry("1", paragraphs: [new Paragraph("[Ann]: hi\n[Bob]: yo")]));
        store.Characters.Add(new Character(CreateName("ann"), NameColor.Default));
        var startStore = new FakeStartEntryStore().WithLoadedStart(Option<EntryId>.Some(CreateEntryId("1")));
        var service = new EditorAuthoringService(store, startStore);

        var issues = AssertSuccess(
            await service.ValidateGamebookAsync(Option<EntryId>.None(), TestContext.Current.CancellationToken));

        var warning = issues.Should().ContainSingle(issue => issue.Code == "unknown-speaker").Which;
        warning.Severity.Should().Be(ValidationSeverity.Warning);
        warning.Message.Should().Contain("Bob");
    }

    [Fact]
    public async Task CharacterOperations_AddRenameCountAndDelete_DelegateToStore()
    {
        var store = new FakeGamebookStore()
            .WithEntries(CreateEntry("1", paragraphs: [new Paragraph("[Ann]: hi\n[Ann]: yo")]));
        var service = new EditorAuthoringService(store, new FakeStartEntryStore());
        var ct = TestContext.Current.CancellationToken;

        AssertSuccess(await service.AddCharacterAsync(" Ann ", NameColor.Default, ct));
        AssertSuccess(await service.CountCharacterLinesAsync(CreateName("Ann"), ct)).Should().Be(2);
        AssertSuccess(await service.RenameCharacterAsync(CreateName("Ann"), "Anna", ct)).Should().Be(2);
        AssertSuccess(await service.LoadCharactersAsync(ct)).Single().Name.Value.Should().Be("Anna");
        AssertSuccess(await service.DeleteCharacterAsync(CreateName("Anna"), ct)).Should().Be(2);
        AssertSuccess(await service.LoadCharactersAsync(ct)).Should().BeEmpty();
    }

    [Fact]
    public async Task CharacterOperations_InvalidNameOrDuplicate_ReturnErrors()
    {
        var store = new FakeGamebookStore();
        var service = new EditorAuthoringService(store, new FakeStartEntryStore());
        var ct = TestContext.Current.CancellationToken;
        AssertSuccess(await service.AddCharacterAsync("Ann", NameColor.Default, ct));

        AssertFailure(await service.AddCharacterAsync("[Bad]", NameColor.Default, ct)).Should().BeOfType<InvalidCharacter>();
        AssertFailure(await service.AddCharacterAsync("ANN", NameColor.Default, ct)).Should().BeOfType<CharacterAlreadyExists>();
        AssertFailure(await service.RenameCharacterAsync(CreateName("Ann"), string.Empty, ct)).Should().BeOfType<InvalidCharacter>();
        AssertFailure(await service.SetCharacterColorAsync(CreateName("Zed"), NameColor.Default, ct)).Should().BeOfType<CharacterDoesNotExist>();
    }

    private static CharacterName CreateName(string value) =>
        CharacterName.Create(value).Match(static name => name, static error => throw new XunitException(error.Message));

    private static ValidationIssue AssertIssue(
        ImmutableArray<ValidationIssue> issues,
        ValidationSeverity severity,
        string code,
        string entryCode) =>
        issues.Where(issue =>
                issue.Severity == severity
                && issue.Code == code
                && issue.EntryId is { } entryId
                && entryId.Code.Value == entryCode).Should().ContainSingle().Which;

    private static void AssertOptionSome(Option<EntryId> option, EntryId expected)
    {
        var value = option.Match(
            onSome: static entryId => entryId,
            onNone: static () => throw new XunitException("Expected a selected start entry."));

        value.Should().Be(expected);
    }

    private static void AssertMappedReaderError(ReaderError readerError, EditorError editorError)
    {
        switch (readerError)
        {
            case EntryNotFound notFound:
                var missing = editorError.Should().BeOfType<EntryDoesNotExist>().Which;
                missing.Id.Should().Be(notFound.Id);
                break;

            case DatabaseFailure failure:
                var databaseFailure = editorError.Should().BeOfType<EditorDatabaseFailure>().Which;
                databaseFailure.Message.Should().Be(failure.Message);
                break;

            default:
                throw new XunitException($"Unhandled reader error {readerError.GetType().Name}.");
        }
    }

    private static SaveEntryCommand CreateCommand(
        string act = "1",
        string chapter = "2",
        string scene = "3",
        string code = "4A",
        string text = "A quiet room.",
        params SaveChoiceCommand[] choices) =>
        new(
            act,
            chapter,
            scene,
            code,
            text,
            [.. choices]);

    private static Entry CreateEntry(
        string code,
        Paragraph[]? paragraphs = null,
        Choice[]? choices = null) =>
        new(
            CreateEntryId(code),
            [.. paragraphs ?? [new Paragraph($"Entry {code}.")]],
            [.. choices ?? []]);

    private static Choice CreateChoice(string text, string targetCode) =>
        new(text, CreateEntryId(targetCode));

    private static EntryId CreateEntryId(string code) =>
        new(new ActId("1"), new ChapterId("2"), new SceneId("3"), new EntryCode(code));

    private static T AssertSuccess<T>(Result<T, EditorError> result) =>
        result.Match(
            onSuccess: static value => value,
            onFailure: error => throw new XunitException($"Expected success but got {error}."));

    private static EditorError AssertFailure<T>(Result<T, EditorError> result) =>
        result.Match(
            onSuccess: static _ => throw new XunitException("Expected failure."),
            onFailure: static error => error);
}
