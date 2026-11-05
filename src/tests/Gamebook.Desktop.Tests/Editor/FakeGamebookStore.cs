using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;

namespace Gamebook.Desktop.Tests.Editor;

internal sealed class FakeGamebookStore(params Entry[] entries) : IGamebookStore
{
    private readonly Dictionary<EntryId, Entry> entries = entries.ToDictionary(entry => entry.Id);
    private readonly Dictionary<EntryId, ImmutableArray<EntryReference>> inboundReferences = [];
    private EntryId? delayedLoadEntryId;
    private TaskCompletionSource? delayedLoadStarted;
    private TaskCompletionSource? delayedLoadReleased;
    private TaskCompletionSource? delayedSaveStarted;
    private TaskCompletionSource? delayedSaveReleased;
    private TaskCompletionSource? delayedEntriesLoadStarted;
    private TaskCompletionSource? delayedEntriesLoadReleased;
    private int delayNextEntriesLoad;

    public List<Entry> SavedEntries { get; } = [];

    public List<EntryId> DeletedEntries { get; } = [];

    public EntryId? ConfiguredStartEntryId { get; set; }

    public Result<Unit, EditorError>? SaveResult { get; init; }

    public void Replace(params Entry[] entries)
    {
        this.entries.Clear();

        foreach (var entry in entries)
        {
            this.entries.Add(entry.Id, entry);
        }
    }

    public void SetInboundReferences(EntryId target, params EntryReference[] references) =>
        inboundReferences[target] = [.. references];

    public void DelayLoad(EntryId id)
    {
        delayedLoadEntryId = id;
        delayedLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedLoadReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Task WaitForDelayedLoadToStartAsync(CancellationToken ct) =>
        (delayedLoadStarted ?? throw new InvalidOperationException("No delayed load was configured."))
        .Task.WaitAsync(ct);

    public void ReleaseDelayedLoad() =>
        (delayedLoadReleased ?? throw new InvalidOperationException("No delayed load was configured."))
        .TrySetResult();

    public void DelayNextEntriesLoad()
    {
        delayedEntriesLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedEntriesLoadReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Volatile.Write(ref delayNextEntriesLoad, 1);
    }

    public Task WaitForDelayedEntriesLoadToStartAsync(CancellationToken ct) =>
        (delayedEntriesLoadStarted ?? throw new InvalidOperationException("No delayed entries load was configured."))
        .Task.WaitAsync(ct);

    public void ReleaseDelayedEntriesLoad() =>
        (delayedEntriesLoadReleased ?? throw new InvalidOperationException("No delayed entries load was configured."))
        .TrySetResult();

    public void DelaySave()
    {
        delayedSaveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedSaveReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Task WaitForDelayedSaveToStartAsync(CancellationToken ct) =>
        (delayedSaveStarted ?? throw new InvalidOperationException("No delayed save was configured."))
        .Task.WaitAsync(ct);

    public void ReleaseDelayedSave() =>
        (delayedSaveReleased ?? throw new InvalidOperationException("No delayed save was configured."))
        .TrySetResult();

    public async Task<Result<Entry, EditorError>> LoadEntry(EntryId id, CancellationToken ct)
    {
        if (this.delayedLoadEntryId is EntryId delayedLoadEntryId && id == delayedLoadEntryId)
        {
            delayedLoadStarted!.TrySetResult();
            await delayedLoadReleased!.Task.WaitAsync(ct);
        }

        return
            entries.TryGetValue(id, out var entry)
                ? Result<Entry, EditorError>.Success(entry)
                : Result<Entry, EditorError>.Failure(new EntryDoesNotExist(id));
    }

    public Task<Result<ImmutableArray<EntryId>, EditorError>> GetEntryIds(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, EditorError>.Success([.. entries.Keys]));

    public Task<Result<Unit, EditorError>> CreateEntryIfAbsent(Entry entry, CancellationToken ct)
    {
        entries.TryAdd(entry.Id, entry);
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public async Task<Result<Unit, EditorError>> SaveEntry(Entry entry, CancellationToken ct)
    {
        SavedEntries.Add(entry);

        if (delayedSaveStarted is not null && delayedSaveReleased is not null)
        {
            delayedSaveStarted.TrySetResult();
            await delayedSaveReleased.Task.WaitAsync(ct);
        }

        if (SaveResult is { } result)
        {
            return result;
        }

        entries[entry.Id] = entry;
        return Result<Unit, EditorError>.Success(Unit.Value);
    }

    public Task<Result<Unit, EditorError>> DeleteEntry(EntryId id, CancellationToken ct)
    {
        if (inboundReferences.TryGetValue(id, out var references) && !references.IsEmpty)
        {
            return Task.FromResult(
                Result<Unit, EditorError>.Failure(new EntryHasInboundReferences(id, references)));
        }

        if (ConfiguredStartEntryId == id)
        {
            return Task.FromResult(
                Result<Unit, EditorError>.Failure(new EntryIsConfiguredStart(id)));
        }

        if (!entries.Remove(id))
        {
            return Task.FromResult(
                Result<Unit, EditorError>.Failure(new EntryDoesNotExist(id)));
        }

        DeletedEntries.Add(id);
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public async Task<Result<ImmutableArray<Entry>, EditorError>> LoadEntries(CancellationToken ct)
    {
        var entries = this.entries.Values.ToImmutableArray();

        if (Interlocked.Exchange(ref delayNextEntriesLoad, 0) != 0)
        {
            delayedEntriesLoadStarted!.TrySetResult();
            await delayedEntriesLoadReleased!.Task.WaitAsync(ct);
        }

        return Result<ImmutableArray<Entry>, EditorError>.Success(entries);
    }

    public List<Character> Characters { get; } = [];

    public Task<Result<ImmutableArray<Character>, EditorError>> LoadCharacters(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<Character>, EditorError>.Success(
            [.. Characters.OrderBy(character => character.Name.Value, StringComparer.OrdinalIgnoreCase)]));

    public Task<Result<Unit, EditorError>> AddCharacter(Character character, CancellationToken ct)
    {
        if (Characters.Any(existing => existing.Name.Equals(character.Name)))
        {
            return Task.FromResult(Result<Unit, EditorError>.Failure(new CharacterAlreadyExists(character.Name)));
        }

        Characters.Add(character);
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public Task<Result<Unit, EditorError>> SetCharacterColor(CharacterName name, NameColor color, CancellationToken ct)
    {
        var index = Characters.FindIndex(existing => existing.Name.Equals(name));
        if (index < 0)
        {
            return Task.FromResult(Result<Unit, EditorError>.Failure(new CharacterDoesNotExist(name)));
        }

        Characters[index] = Characters[index] with { Color = color };
        return Task.FromResult(Result<Unit, EditorError>.Success(Unit.Value));
    }

    public Task<Result<int, EditorError>> RenameCharacter(CharacterName from, CharacterName to, CancellationToken ct)
    {
        var index = Characters.FindIndex(existing => existing.Name.Equals(from));
        if (index < 0)
        {
            return Task.FromResult(Result<int, EditorError>.Failure(new CharacterDoesNotExist(from)));
        }

        if (!from.Equals(to) && Characters.Any(existing => existing.Name.Equals(to)))
        {
            return Task.FromResult(Result<int, EditorError>.Failure(new CharacterAlreadyExists(to)));
        }

        var count = 0;
        foreach (var entry in entries.Values.ToList())
        {
            var paragraphs = entry.Paragraphs
                .Select(paragraph =>
                {
                    var (text, renamed) = SpeakerTagParser.Rename(paragraph.Text, from.Value, to.Value);
                    count += renamed;
                    return new Paragraph(text);
                })
                .ToImmutableArray();
            entries[entry.Id] = new Entry(entry.Id, paragraphs, entry.Choices);
        }

        Characters[index] = Characters[index] with { Name = to };
        return Task.FromResult(Result<int, EditorError>.Success(count));
    }

    public Task<Result<int, EditorError>> DeleteCharacter(CharacterName name, CancellationToken ct)
    {
        var index = Characters.FindIndex(existing => existing.Name.Equals(name));
        if (index < 0)
        {
            return Task.FromResult(Result<int, EditorError>.Failure(new CharacterDoesNotExist(name)));
        }

        Characters.RemoveAt(index);
        return CountCharacterLines(name, ct);
    }

    public Task<Result<int, EditorError>> CountCharacterLines(CharacterName name, CancellationToken ct) =>
        Task.FromResult(Result<int, EditorError>.Success(
            entries.Values.Sum(entry => entry.Paragraphs.Sum(paragraph => SpeakerTagParser.CountLines(paragraph.Text, name.Value)))));
}
