using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Xunit.Sdk;

namespace Gamebook.Application.Tests.Authoring;

public sealed class EditorAuthoringServiceTests
{
    public static TheoryData<ReaderError> StartStoreReaderErrors =>
        new()
        {
            new EntryNotFound(CreateEntryId("9Z")),
            new DatabaseFailure("start-store failed"),
        };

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

        Assert.Equal(CreateEntryId("4A"), savedEntry.Id);
        Assert.Equal(
            ["Lantern light flickered.", "Dust swirled near the door."],
            savedEntry.Paragraphs.Select(paragraph => paragraph.Text).ToArray());
        Assert.Equal(["Wait", "Open the door"], savedEntry.Choices.Select(choice => choice.Text).ToArray());
        Assert.Equal(
            [CreateEntryId("4A"), externalTarget],
            savedEntry.Choices.Select(choice => choice.Target).ToArray());
        Assert.Equal(savedEntry, Assert.Single(store.SaveRequests));
        Assert.Empty(store.CreateRequests);
        Assert.Equal(
            ["save-entry:1/2/3/4A"],
            operationLog);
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

        Assert.IsType<InvalidEntryDraft>(error);
        Assert.Empty(store.SaveRequests);
        Assert.Empty(store.CreateRequests);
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

        var missing = Assert.IsType<EntryDoesNotExist>(error);
        Assert.Equal(missingTarget, missing.Id);
        Assert.Single(store.SaveRequests);
        Assert.False(store.ContainsEntry(CreateEntryId("4A")));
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

        Assert.Equal(placeholderId, placeholder.Id);
        Assert.Empty(placeholder.Paragraphs);
        Assert.Empty(placeholder.Choices);
        Assert.Equal(placeholder, Assert.Single(store.CreateRequests));
        Assert.Empty(store.SaveRequests);
        Assert.Equal(["create-entry:1/2/3/7C"], operationLog);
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

        Assert.IsType<InvalidEntryDraft>(error);
        Assert.Empty(store.CreateRequests);
        Assert.Empty(store.SaveRequests);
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

        var conflict = Assert.IsType<EntryAlreadyExists>(error);
        Assert.Equal(placeholderId, conflict.Id);
        Assert.Single(store.CreateRequests);
        Assert.Empty(store.SaveRequests);
        Assert.Equal(
            existingEntry,
            AssertSuccess(await store.LoadEntry(placeholderId, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenInboundReferencesExist_ReturnsStructuredFailureFromAtomicDelete()
    {
        var operationLog = new List<string>();
        var targetId = CreateEntryId("4A");
        var configuredStart = CreateEntryId("4B");
        var references = ImmutableArray.Create(
            new EntryReference(CreateEntryId("3B"), "Enter the library"),
            new EntryReference(CreateEntryId("5C"), "Go back downstairs"));
        var store = new FakeGamebookStore(operationLog)
            .WithEntries(CreateEntry("4A"))
            .WithInboundReferences(targetId, references);
        var startStore = new FakeStartEntryStore(operationLog)
            .WithLoadedStart(Option<EntryId>.Some(configuredStart));
        var service = new EditorAuthoringService(store, startStore);

        var error = AssertFailure(
            await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

        var blocked = Assert.IsType<EntryHasInboundReferences>(error);
        Assert.Equal(targetId, blocked.Id);
        Assert.Equal(references, blocked.References);
        var request = Assert.Single(store.DeleteRequests);
        Assert.Equal(targetId, request.Id);
        AssertOptionSome(request.ConfiguredStartEntryId, configuredStart);
        Assert.Equal(1, startStore.LoadCallCount);
        Assert.True(store.ContainsEntry(targetId));
        Assert.Equal(
            ["load-start", "delete-entry:1/2/3/4A:start:1/2/3/4B"],
            operationLog);
    }

    [Fact]
    public async Task DeleteEntryAsync_WhenEntryIsConfiguredStart_ReturnsSpecificFailureFromAtomicDelete()
    {
        var operationLog = new List<string>();
        var targetId = CreateEntryId("4A");
        var store = new FakeGamebookStore(operationLog)
            .WithEntries(CreateEntry("4A"));
        var startStore = new FakeStartEntryStore(operationLog)
            .WithLoadedStart(Option<EntryId>.Some(targetId));
        var service = new EditorAuthoringService(store, startStore);

        var error = AssertFailure(
            await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

        var configuredStart = Assert.IsType<EntryIsConfiguredStart>(error);
        Assert.Equal(targetId, configuredStart.Id);
        var request = Assert.Single(store.DeleteRequests);
        Assert.Equal(targetId, request.Id);
        AssertOptionSome(request.ConfiguredStartEntryId, targetId);
        Assert.True(store.ContainsEntry(targetId));
        Assert.Equal(
            ["load-start", "delete-entry:1/2/3/4A:start:1/2/3/4A"],
            operationLog);
    }

    [Fact]
    public async Task DeleteEntryAsync_UnreferencedNonStartEntry_IsDeleted()
    {
        var operationLog = new List<string>();
        var targetId = CreateEntryId("4A");
        var configuredStart = CreateEntryId("4B");
        var store = new FakeGamebookStore(operationLog)
            .WithEntries(CreateEntry("4A"));
        var startStore = new FakeStartEntryStore(operationLog)
            .WithLoadedStart(Option<EntryId>.Some(CreateEntryId("4B")));
        var service = new EditorAuthoringService(store, startStore);

        var deleted = AssertSuccess(
            await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

        Assert.Equal(Unit.Value, deleted);
        var request = Assert.Single(store.DeleteRequests);
        Assert.Equal(targetId, request.Id);
        AssertOptionSome(request.ConfiguredStartEntryId, configuredStart);
        Assert.False(store.ContainsEntry(targetId));
        Assert.Equal(
            ["load-start", "delete-entry:1/2/3/4A:start:1/2/3/4B"],
            operationLog);
    }

    [Theory]
    [MemberData(nameof(StartStoreReaderErrors))]
    public async Task DeleteEntryAsync_StartStoreLoadFailure_IsMappedToEditorError(ReaderError readerError)
    {
        var targetId = CreateEntryId("4A");
        var store = new FakeGamebookStore()
            .WithInboundReferences(targetId, []);
        var startStore = new FakeStartEntryStore()
            .WithLoadFailure(readerError);
        var service = new EditorAuthoringService(store, startStore);

        var error = AssertFailure(
            await service.DeleteEntryAsync(targetId, TestContext.Current.CancellationToken));

        AssertMappedReaderError(readerError, error);
        Assert.Empty(store.DeleteRequests);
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
        Assert.Equal(0, store.LoadEntriesCallCount);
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
        Assert.Empty(startStore.SaveRequests);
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

        Assert.IsType<StartEntrySelectionRequired>(error);
        Assert.Equal(0, store.LoadEntriesCallCount);
        Assert.Empty(startStore.SaveRequests);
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

        Assert.Equal(
            ["load-start", "save-start:1/2/3/1", "load-entries"],
            operationLog);
        AssertOptionSome(startStore.SaveRequests.Single(), selectedStart);
        var ending = Assert.Single(issues);
        Assert.Equal(ValidationSeverity.Info, ending.Severity);
        Assert.Equal("ending", ending.Code);
        Assert.Equal("2", ending.EntryId!.Value.Code.Value);
    }

    [Fact]
    public async Task DeleteEntryAsync_PropagatesCancellationTokenToStartLookupAndAtomicDelete()
    {
        using var cancellation = new CancellationTokenSource();
        var targetId = CreateEntryId("4A");
        var configuredStart = CreateEntryId("4B");
        var store = new FakeGamebookStore()
            .WithEntries(CreateEntry("4A"));
        var startStore = new FakeStartEntryStore()
            .WithLoadedStart(Option<EntryId>.Some(configuredStart));
        var service = new EditorAuthoringService(store, startStore);

        var deleted = AssertSuccess(await service.DeleteEntryAsync(targetId, cancellation.Token));

        Assert.Equal(Unit.Value, deleted);
        Assert.Equal([cancellation.Token], startStore.LoadCancellationTokens);
        var request = Assert.Single(store.DeleteRequests);
        Assert.Equal(cancellation.Token, request.CancellationToken);
        AssertOptionSome(request.ConfiguredStartEntryId, configuredStart);
    }

    private static ValidationIssue AssertIssue(
        ImmutableArray<ValidationIssue> issues,
        ValidationSeverity severity,
        string code,
        string entryCode) =>
        Assert.Single(
            issues.Where(issue =>
                issue.Severity == severity
                && issue.Code == code
                && issue.EntryId is { } entryId
                && entryId.Code.Value == entryCode));

    private static void AssertOptionSome(Option<EntryId> option, EntryId expected)
    {
        var value = option.Match(
            onSome: static entryId => entryId,
            onNone: static () => throw new XunitException("Expected a selected start entry."));

        Assert.Equal(expected, value);
    }

    private static void AssertMappedReaderError(ReaderError readerError, EditorError editorError)
    {
        switch (readerError)
        {
            case EntryNotFound notFound:
                var missing = Assert.IsType<EntryDoesNotExist>(editorError);
                Assert.Equal(notFound.Id, missing.Id);
                break;

            case DatabaseFailure failure:
                var databaseFailure = Assert.IsType<EditorDatabaseFailure>(editorError);
                Assert.Equal(failure.Message, databaseFailure.Message);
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
            choices.ToImmutableArray());

    private static Entry CreateEntry(
        string code,
        Paragraph[]? paragraphs = null,
        Choice[]? choices = null) =>
        new(
            CreateEntryId(code),
            (paragraphs ?? [new Paragraph($"Entry {code}.")]).ToImmutableArray(),
            (choices ?? []).ToImmutableArray());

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

file sealed class FakeGamebookStore(List<string>? operationLog = null) : IGamebookStore
{
    private readonly List<string>? _operationLog = operationLog;
    private readonly Dictionary<EntryId, Entry> _entries = [];
    private readonly HashSet<EntryId> _existingEntryIds = [];
    private readonly Dictionary<EntryId, ImmutableArray<EntryReference>> _inboundReferences = [];
    private Result<Unit, EditorError>? _saveFailure;
    private Result<Unit, EditorError>? _createFailure;
    private Result<Unit, EditorError>? _deleteFailure;

    public List<Entry> SaveRequests { get; } = [];

    public List<Entry> CreateRequests { get; } = [];

    public List<DeleteEntryRequest> DeleteRequests { get; } = [];

    public int LoadEntriesCallCount { get; private set; }

    public FakeGamebookStore WithEntries(params Entry[] entries)
    {
        foreach (var entry in entries)
        {
            _entries[entry.Id] = entry;
            _existingEntryIds.Add(entry.Id);
        }

        return this;
    }

    public FakeGamebookStore WithExistingEntry(EntryId id)
    {
        _existingEntryIds.Add(id);
        return this;
    }

    public FakeGamebookStore WithInboundReferences(EntryId id, ImmutableArray<EntryReference> references)
    {
        _inboundReferences[id] = references;
        return this;
    }

    public FakeGamebookStore WithSaveFailure(EditorError error)
    {
        _saveFailure = Result<Unit, EditorError>.Failure(error);
        return this;
    }

    public FakeGamebookStore WithCreateFailure(EditorError error)
    {
        _createFailure = Result<Unit, EditorError>.Failure(error);
        return this;
    }

    public FakeGamebookStore WithDeleteFailure(EditorError error)
    {
        _deleteFailure = Result<Unit, EditorError>.Failure(error);
        return this;
    }

    public bool ContainsEntry(EntryId id) => _entries.ContainsKey(id);

    public Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken ct) =>
        Task.FromResult(
            _entries.TryGetValue(id, out var entry)
                ? Result<Entry, EditorError>.Success(entry)
                : Result<Entry, EditorError>.Failure(new EntryDoesNotExist(id)));

    public Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, EditorError>.Success(_entries.Keys.ToImmutableArray()));

    public Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken ct)
    {
        SaveRequests.Add(entry);
        _operationLog?.Add($"save-entry:{FormatEntryId(entry.Id)}");

        if (_saveFailure is { } failure)
        {
            return Task.FromResult(failure);
        }

        foreach (var target in entry.Choices.Select(choice => choice.Target).Distinct())
        {
            if (target != entry.Id && !_existingEntryIds.Contains(target))
            {
                return Task.FromResult(Result<Unit, EditorError>.Failure(new EntryDoesNotExist(target)));
            }
        }

        _entries[entry.Id] = entry;
        _existingEntryIds.Add(entry.Id);
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public Task<Result<Unit, EditorError>> CreateEntryIfAbsent(Entry entry, CancellationToken ct)
    {
        CreateRequests.Add(entry);
        _operationLog?.Add($"create-entry:{FormatEntryId(entry.Id)}");

        if (_createFailure is { } failure)
        {
            return Task.FromResult(failure);
        }

        if (_existingEntryIds.Contains(entry.Id))
        {
            return Task.FromResult(Result<Unit, EditorError>.Failure(new EntryAlreadyExists(entry.Id)));
        }

        _entries[entry.Id] = entry;
        _existingEntryIds.Add(entry.Id);
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public Task<Result<Unit, EditorError>> DeleteEntry(
        EntryId id,
        Option<EntryId> configuredStartEntryId,
        CancellationToken ct)
    {
        var request = new DeleteEntryRequest(id, configuredStartEntryId, ct);
        DeleteRequests.Add(request);
        _operationLog?.Add($"delete-entry:{FormatEntryId(id)}:start:{FormatOption(configuredStartEntryId)}");

        if (_deleteFailure is { } failure)
        {
            return Task.FromResult(failure);
        }

        if (_inboundReferences.TryGetValue(id, out var references)
            && !references.IsEmpty)
        {
            return Task.FromResult(Result<Unit, EditorError>.Failure(new EntryHasInboundReferences(id, references)));
        }

        var isConfiguredStart = configuredStartEntryId.Match(
            onSome: entryId => entryId == id,
            onNone: static () => false);

        if (isConfiguredStart)
        {
            return Task.FromResult(Result<Unit, EditorError>.Failure(new EntryIsConfiguredStart(id)));
        }

        _entries.Remove(id);
        _existingEntryIds.Remove(id);
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken ct)
    {
        LoadEntriesCallCount++;
        _operationLog?.Add("load-entries");
        return Task.FromResult(Result<ImmutableArray<Entry>, EditorError>.Success(_entries.Values.ToImmutableArray()));
    }

    private static string FormatEntryId(EntryId entryId) =>
        $"{entryId.Act.Value}/{entryId.Chapter.Value}/{entryId.Scene.Value}/{entryId.Code.Value}";

    private static string FormatOption(Option<EntryId> option) =>
        option.Match(
            onSome: FormatEntryId,
            onNone: static () => "<none>");
}

file sealed class FakeStartEntryStore(List<string>? operationLog = null) : IGamebookStartEntryStore
{
    private readonly List<string>? _operationLog = operationLog;
    private Result<Option<EntryId>, ReaderError> _loadResult =
        Result<Option<EntryId>, ReaderError>.Success(Option<EntryId>.None());
    private Result<Option<EntryId>, ReaderError>? _saveFailure;

    public int LoadCallCount { get; private set; }

    public List<Option<EntryId>> SaveRequests { get; } = [];

    public List<CancellationToken> LoadCancellationTokens { get; } = [];

    public FakeStartEntryStore WithLoadedStart(Option<EntryId> startEntryId)
    {
        _loadResult = Result<Option<EntryId>, ReaderError>.Success(startEntryId);
        return this;
    }

    public FakeStartEntryStore WithLoadFailure(ReaderError error)
    {
        _loadResult = Result<Option<EntryId>, ReaderError>.Failure(error);
        return this;
    }

    public FakeStartEntryStore WithSaveFailure(ReaderError error)
    {
        _saveFailure = Result<Option<EntryId>, ReaderError>.Failure(error);
        return this;
    }

    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct)
    {
        LoadCallCount++;
        LoadCancellationTokens.Add(ct);
        _operationLog?.Add("load-start");
        return Task.FromResult(_loadResult);
    }

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct)
    {
        SaveRequests.Add(startEntryId);
        _operationLog?.Add($"save-start:{FormatOption(startEntryId)}");

        if (_saveFailure is { } failure)
        {
            return Task.FromResult(failure);
        }

        _loadResult = Result<Option<EntryId>, ReaderError>.Success(startEntryId);
        return Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
    }

    private static string FormatOption(Option<EntryId> startEntryId) =>
        startEntryId.Match(
            onSome: entryId => $"{entryId.Act.Value}/{entryId.Chapter.Value}/{entryId.Scene.Value}/{entryId.Code.Value}",
            onNone: static () => "<none>");
}

file sealed record DeleteEntryRequest(
    EntryId Id,
    Option<EntryId> ConfiguredStartEntryId,
    CancellationToken CancellationToken);
