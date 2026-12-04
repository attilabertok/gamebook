using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Application.Tests.Component.Authoring;

internal sealed class FakeGamebookStore(List<string>? operationLog = null) : IGamebookStore
{
    private readonly List<string>? operationLog = operationLog;
    private readonly Dictionary<EntryId, Entry> entries = [];
    private readonly HashSet<EntryId> existingEntryIds = [];
    private readonly Dictionary<EntryId, ImmutableArray<EntryReference>> inboundReferences = [];
    private EntryId? configuredStartEntryIdAtDelete;
    private Result<Unit, EditorErrorBase>? saveFailure;
    private Result<Unit, EditorErrorBase>? createFailure;
    private Result<Unit, EditorErrorBase>? deleteFailure;

    public List<Entry> SaveRequests { get; } = [];

    public List<Entry> CreateRequests { get; } = [];

    public List<DeleteEntryRequest> DeleteRequests { get; } = [];

    public int LoadEntriesCallCount { get; private set; }

    public List<Character> Characters { get; } = [];

    public FakeGamebookStore WithEntries(params Entry[] entries)
    {
        foreach (var entry in entries)
        {
            this.entries[entry.Id] = entry;
            existingEntryIds.Add(entry.Id);
        }

        return this;
    }

    public FakeGamebookStore WithExistingEntry(EntryId id)
    {
        existingEntryIds.Add(id);
        return this;
    }

    public FakeGamebookStore WithInboundReferences(EntryId id, ImmutableArray<EntryReference> references)
    {
        inboundReferences[id] = references;
        return this;
    }

    public FakeGamebookStore WithConfiguredStartAtDelete(EntryId id)
    {
        configuredStartEntryIdAtDelete = id;
        return this;
    }

    public FakeGamebookStore WithSaveFailure(EditorErrorBase error)
    {
        saveFailure = Result<Unit, EditorErrorBase>.Failure(error);
        return this;
    }

    public FakeGamebookStore WithCreateFailure(EditorErrorBase error)
    {
        createFailure = Result<Unit, EditorErrorBase>.Failure(error);
        return this;
    }

    public FakeGamebookStore WithDeleteFailure(EditorErrorBase error)
    {
        deleteFailure = Result<Unit, EditorErrorBase>.Failure(error);
        return this;
    }

    public bool ContainsEntry(EntryId id) => entries.ContainsKey(id);

    public Task<Result<Entry, EditorErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default) =>
        Task.FromResult(
            entries.TryGetValue(id, out var entry)
                ? Result<Entry, EditorErrorBase>.Success(entry)
                : Result<Entry, EditorErrorBase>.Failure(new EntryDoesNotExist(id)));

    public Task<Result<ImmutableArray<EntryId>, EditorErrorBase>> GetEntryIds(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, EditorErrorBase>.Success([.. entries.Keys]));

    public Task<Result<Unit, EditorErrorBase>> SaveEntry(Entry entry, CancellationToken cancellationToken = default)
    {
        SaveRequests.Add(entry);
        operationLog?.Add($"save-entry:{entry.Id.Format()}");

        if (saveFailure is { } failure)
        {
            return Task.FromResult(failure);
        }

        foreach (var target in entry.Choices.Select(choice => choice.Target).Distinct())
        {
            if (target != entry.Id && !existingEntryIds.Contains(target))
            {
                return Task.FromResult(Result<Unit, EditorErrorBase>.Failure(new EntryDoesNotExist(target)));
            }
        }

        entries[entry.Id] = entry;
        existingEntryIds.Add(entry.Id);
        return Task.FromResult(Result<Unit, EditorErrorBase>.Success(Unit.Value));
    }

    public Task<Result<Unit, EditorErrorBase>> CreateEntryIfAbsent(Entry entry, CancellationToken cancellationToken = default)
    {
        CreateRequests.Add(entry);
        operationLog?.Add($"create-entry:{entry.Id.Format()}");

        if (createFailure is { } failure)
        {
            return Task.FromResult(failure);
        }

        if (existingEntryIds.Contains(entry.Id))
        {
            return Task.FromResult(Result<Unit, EditorErrorBase>.Failure(new EntryAlreadyExists(entry.Id)));
        }

        entries[entry.Id] = entry;
        existingEntryIds.Add(entry.Id);
        return Task.FromResult(Result<Unit, EditorErrorBase>.Success(Unit.Value));
    }

    public Task<Result<Unit, EditorErrorBase>> DeleteEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        var request = new DeleteEntryRequest(id, cancellationToken);
        DeleteRequests.Add(request);
        operationLog?.Add($"delete-entry:{id.Format()}");

        if (deleteFailure is { } failure)
        {
            return Task.FromResult(failure);
        }

        if (inboundReferences.TryGetValue(id, out var references)
            && !references.IsEmpty)
        {
            return Task.FromResult(Result<Unit, EditorErrorBase>.Failure(new EntryHasInboundReferences(id, references)));
        }

        var isConfiguredStart = configuredStartEntryIdAtDelete is { } configuredStartAtDelete && configuredStartAtDelete == id;

        if (isConfiguredStart)
        {
            return Task.FromResult(Result<Unit, EditorErrorBase>.Failure(new EntryIsConfiguredStart(id)));
        }

        entries.Remove(id);
        existingEntryIds.Remove(id);
        return Task.FromResult(Result<Unit, EditorErrorBase>.Success(Unit.Value));
    }

    public Task<Result<ImmutableArray<Entry>, EditorErrorBase>> LoadEntries(CancellationToken cancellationToken = default)
    {
        LoadEntriesCallCount++;
        operationLog?.Add("load-entries");
        return Task.FromResult(Result<ImmutableArray<Entry>, EditorErrorBase>.Success([.. entries.Values]));
    }

    public Task<Result<ImmutableArray<Character>, EditorErrorBase>> LoadCharacters(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<ImmutableArray<Character>, EditorErrorBase>.Success(
            [.. Characters.OrderBy(character => character.Name.Value, StringComparer.OrdinalIgnoreCase)]));

    public Task<Result<Unit, EditorErrorBase>> AddCharacter(Character character, CancellationToken cancellationToken = default)
    {
        if (Characters.Any(existing => existing.Name.Equals(character.Name)))
        {
            return Task.FromResult(Result<Unit, EditorErrorBase>.Failure(new CharacterAlreadyExists(character.Name)));
        }

        Characters.Add(character);
        return Task.FromResult(Result<Unit, EditorErrorBase>.Success(Unit.Value));
    }

    public Task<Result<Unit, EditorErrorBase>> SetCharacterColor(CharacterName name, NameColor color, CancellationToken cancellationToken = default)
    {
        var index = Characters.FindIndex(existing => existing.Name.Equals(name));
        if (index < 0)
        {
            return Task.FromResult(Result<Unit, EditorErrorBase>.Failure(new CharacterDoesNotExist(name)));
        }

        Characters[index] = Characters[index] with { Color = color };
        return Task.FromResult(Result<Unit, EditorErrorBase>.Success(Unit.Value));
    }

    public Task<Result<int, EditorErrorBase>> RenameCharacter(CharacterReferenceRename rename, CancellationToken cancellationToken = default)
    {
        var index = Characters.FindIndex(existing => existing.Name.Equals(rename.From));
        if (index < 0)
        {
            return Task.FromResult(Result<int, EditorErrorBase>.Failure(new CharacterDoesNotExist(rename.From)));
        }

        if (!rename.From.Equals(rename.To) && Characters.Any(existing => existing.Name.Equals(rename.To)))
        {
            return Task.FromResult(Result<int, EditorErrorBase>.Failure(new CharacterAlreadyExists(rename.To)));
        }

        var count = 0;
        foreach (var entry in entries.Values.ToList())
        {
            var paragraphs = entry.Paragraphs
                .Select(paragraph =>
                {
                    var (text, renamed) = rename.Apply(paragraph.Text);
                    count += renamed;
                    return new Paragraph(text);
                })
                .ToImmutableArray();
            entries[entry.Id] = new Entry(entry.Id, paragraphs, entry.Choices);
        }

        Characters[index] = Characters[index] with { Name = rename.To };
        return Task.FromResult(Result<int, EditorErrorBase>.Success(count));
    }

    public Task<Result<int, EditorErrorBase>> DeleteCharacter(CharacterName name, CancellationToken cancellationToken = default)
    {
        var index = Characters.FindIndex(existing => existing.Name.Equals(name));
        if (index < 0)
        {
            return Task.FromResult(Result<int, EditorErrorBase>.Failure(new CharacterDoesNotExist(name)));
        }

        Characters.RemoveAt(index);
        return CountCharacterLines(name, cancellationToken);
    }

    public Task<Result<int, EditorErrorBase>> CountCharacterLines(CharacterName name, CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<int, EditorErrorBase>.Success(
            entries.Values.Sum(entry => entry.Paragraphs.Sum(paragraph => SpeakerTagParser.CountLines(paragraph.Text, name.Value)))));
}
