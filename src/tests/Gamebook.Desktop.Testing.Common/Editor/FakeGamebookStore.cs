using System.Collections.Immutable;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Testing.Common.Editor;

internal sealed class FakeGamebookStore(params Entry[] entries) : IGamebookStore
{
    private readonly Dictionary<EntryId, Entry> entries = entries.ToDictionary(entry => entry.Id);
    private readonly Dictionary<EntryId, ImmutableArray<EntryReference>> inboundReferences = [];
    private EntryId? delayedLoadEntryId;
    private TaskCompletionSource? delayedLoadStarted;
    private TaskCompletionSource? delayedLoadReleased;
    private TaskCompletionSource? delayedSaveStarted;
    private TaskCompletionSource? delayedSaveReleased;
    private TaskCompletionSource? delayedSaveCancellationObserved;
    private TaskCompletionSource? delayedEntriesLoadStarted;
    private TaskCompletionSource? delayedEntriesLoadReleased;
    private TaskCompletionSource? delayedCharactersLoadStarted;
    private TaskCompletionSource? delayedCharactersLoadReleased;
    private int delayNextEntriesLoad;
    private int saveCallCount;
    private int activeSaveCount;
    private int maximumConcurrentSaveCount;
    private bool ignoreDelayedSaveCancellation;

    public List<Entry> SavedEntries { get; } = [];

    public int SaveCallCount => Volatile.Read(ref saveCallCount);

    public int MaximumConcurrentSaveCount => Volatile.Read(ref maximumConcurrentSaveCount);

    public List<EntryId> DeletedEntries { get; } = [];

    public EntryId? ConfiguredStartEntryId { get; set; }

    public Result<Unit, EditorErrorBase>? SaveResult { get; init; }

    public EditorErrorBase? LoadEntriesFailure { get; set; }

    public EditorErrorBase? LoadCharactersFailure { get; set; }

    public List<Character> Characters { get; } = [];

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

    public Task WaitForDelayedLoadToStartAsync(CancellationToken cancellationToken = default) =>
        (delayedLoadStarted ?? throw new InvalidOperationException("No delayed load was configured."))
        .Task.WaitAsync(cancellationToken);

    public void ReleaseDelayedLoad() =>
        (delayedLoadReleased ?? throw new InvalidOperationException("No delayed load was configured."))
        .TrySetResult();

    public void DelayNextEntriesLoad()
    {
        delayedEntriesLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedEntriesLoadReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Volatile.Write(ref delayNextEntriesLoad, 1);
    }

    public Task WaitForDelayedEntriesLoadToStartAsync(CancellationToken cancellationToken = default) =>
        (delayedEntriesLoadStarted ?? throw new InvalidOperationException("No delayed entries load was configured."))
        .Task.WaitAsync(cancellationToken);

    public void ReleaseDelayedEntriesLoad() =>
        (delayedEntriesLoadReleased ?? throw new InvalidOperationException("No delayed entries load was configured."))
        .TrySetResult();

    public void DelayCharactersLoad()
    {
        delayedCharactersLoadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedCharactersLoadReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Task WaitForDelayedCharactersLoadToStartAsync(CancellationToken cancellationToken = default) =>
        (delayedCharactersLoadStarted ?? throw new InvalidOperationException("No delayed characters load was configured."))
        .Task.WaitAsync(cancellationToken);

    public void ReleaseDelayedCharactersLoad() =>
        (delayedCharactersLoadReleased ?? throw new InvalidOperationException("No delayed characters load was configured."))
        .TrySetResult();

    public void DelaySave()
    {
        delayedSaveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedSaveReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedSaveCancellationObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ignoreDelayedSaveCancellation = false;
    }

    public void DelaySaveIgnoringCancellation()
    {
        delayedSaveStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedSaveReleased = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedSaveCancellationObserved = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ignoreDelayedSaveCancellation = true;
    }

    public Task WaitForDelayedSaveToStartAsync(CancellationToken cancellationToken = default) =>
        (delayedSaveStarted ?? throw new InvalidOperationException("No delayed save was configured."))
        .Task.WaitAsync(cancellationToken);

    public Task WaitForDelayedSaveCancellationAsync(CancellationToken cancellationToken = default) =>
        (delayedSaveCancellationObserved ?? throw new InvalidOperationException("No delayed save was configured."))
        .Task.WaitAsync(cancellationToken);

    public void ReleaseDelayedSave() =>
        (delayedSaveReleased ?? throw new InvalidOperationException("No delayed save was configured."))
        .TrySetResult();

    public async Task<Result<Entry, EditorErrorBase>> LoadEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        if (this.delayedLoadEntryId is EntryId delayedLoadEntryId && id == delayedLoadEntryId)
        {
            delayedLoadStarted!.TrySetResult();
            await delayedLoadReleased!.Task.WaitAsync(cancellationToken);
        }

        return
            entries.TryGetValue(id, out var entry)
                ? Result<Entry, EditorErrorBase>.Success(entry)
                : Result<Entry, EditorErrorBase>.Failure(new EntryDoesNotExist(id));
    }

    public Task<Result<ImmutableArray<EntryId>, EditorErrorBase>> GetEntryIds(CancellationToken cancellationToken = default) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, EditorErrorBase>.Success([.. entries.Keys]));

    public Task<Result<Unit, EditorErrorBase>> CreateEntryIfAbsent(Entry entry, CancellationToken cancellationToken = default)
    {
        entries.TryAdd(entry.Id, entry);
        return Task.FromResult(Result<Unit, EditorErrorBase>.Success(Unit.Value));
    }

    public async Task<Result<Unit, EditorErrorBase>> SaveEntry(Entry entry, CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref saveCallCount);
        var activeSaves = Interlocked.Increment(ref activeSaveCount);
        RecordMaximumConcurrentSaves(activeSaves);
        try
        {
            SavedEntries.Add(entry);

            if (delayedSaveStarted is not null && delayedSaveReleased is not null)
            {
                delayedSaveStarted.TrySetResult();
                if (ignoreDelayedSaveCancellation)
                {
                    using var registration = cancellationToken.Register(() => delayedSaveCancellationObserved!.TrySetResult());
                    await delayedSaveReleased.Task;
                }
                else
                {
                    try
                    {
                        await delayedSaveReleased.Task.WaitAsync(cancellationToken);
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        delayedSaveCancellationObserved!.TrySetResult();
                        throw;
                    }
                }
            }

            if (SaveResult is { } result)
            {
                return result;
            }

            entries[entry.Id] = entry;
            return Result<Unit, EditorErrorBase>.Success(Unit.Value);
        }
        finally
        {
            Interlocked.Decrement(ref activeSaveCount);
        }
    }

    public Task<Result<Unit, EditorErrorBase>> DeleteEntry(EntryId id, CancellationToken cancellationToken = default)
    {
        if (inboundReferences.TryGetValue(id, out var references) && !references.IsEmpty)
        {
            return Task.FromResult(
                Result<Unit, EditorErrorBase>.Failure(new EntryHasInboundReferences(id, references)));
        }

        if (ConfiguredStartEntryId == id)
        {
            return Task.FromResult(
                Result<Unit, EditorErrorBase>.Failure(new EntryIsConfiguredStart(id)));
        }

        if (!entries.Remove(id))
        {
            return Task.FromResult(
                Result<Unit, EditorErrorBase>.Failure(new EntryDoesNotExist(id)));
        }

        DeletedEntries.Add(id);
        return Task.FromResult(Result<Unit, EditorErrorBase>.Success(Unit.Value));
    }

    public async Task<Result<ImmutableArray<Entry>, EditorErrorBase>> LoadEntries(CancellationToken cancellationToken = default)
    {
        var entries = this.entries.Values.ToImmutableArray();

        if (Interlocked.Exchange(ref delayNextEntriesLoad, 0) != 0)
        {
            delayedEntriesLoadStarted!.TrySetResult();
            await delayedEntriesLoadReleased!.Task.WaitAsync(cancellationToken);
        }

        return LoadEntriesFailure is { } error
            ? Result<ImmutableArray<Entry>, EditorErrorBase>.Failure(error)
            : Result<ImmutableArray<Entry>, EditorErrorBase>.Success(entries);
    }

    public async Task<Result<ImmutableArray<Character>, EditorErrorBase>> LoadCharacters(CancellationToken cancellationToken = default)
    {
        if (delayedCharactersLoadStarted is not null && delayedCharactersLoadReleased is not null)
        {
            delayedCharactersLoadStarted.TrySetResult();
            await delayedCharactersLoadReleased.Task.WaitAsync(cancellationToken);
        }

        return LoadCharactersFailure is { } error
            ? Result<ImmutableArray<Character>, EditorErrorBase>.Failure(error)
            : Result<ImmutableArray<Character>, EditorErrorBase>.Success(
                [.. Characters.OrderBy(character => character.Name.Value, StringComparer.OrdinalIgnoreCase)]);
    }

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

    private void RecordMaximumConcurrentSaves(int activeSaves)
    {
        var currentMaximum = Volatile.Read(ref maximumConcurrentSaveCount);
        while (activeSaves > currentMaximum)
        {
            var observedMaximum = Interlocked.CompareExchange(ref maximumConcurrentSaveCount, activeSaves, currentMaximum);
            if (observedMaximum == currentMaximum)
            {
                return;
            }

            currentMaximum = observedMaximum;
        }
    }
}
