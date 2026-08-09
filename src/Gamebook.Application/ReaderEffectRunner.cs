using Gamebook.Domain;

namespace Gamebook.Application;

public sealed class ReaderEffectRunner
{
    private readonly IEntrySource _entrySource;

    public ReaderEffectRunner(IEntrySource entrySource)
    {
        _entrySource = entrySource ?? throw new ArgumentNullException(nameof(entrySource));
    }

    public async Task<ReaderMessage> RunAsync(ReaderEffect effect, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(effect);

        return effect switch
        {
            LoadEntry load => new EntryLoaded(await _entrySource.LoadEntry(load.Id, ct)),
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, "Unknown reader effect.")
        };
    }
}
