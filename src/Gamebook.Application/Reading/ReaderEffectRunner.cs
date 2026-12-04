using Gamebook.Domain.Reading.Effects;
using Gamebook.Domain.Reading.Messages;

namespace Gamebook.Application.Reading;

public sealed partial class ReaderEffectRunner(IEntrySource entrySource)
{
    private readonly IEntrySource entrySource = entrySource ?? throw new ArgumentNullException(nameof(entrySource));

    public async Task<ReaderMessageBase> RunAsync(ReaderEffectBase effect, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(effect);

        return effect switch
        {
            LoadEntry load => new EntryLoaded(await entrySource.LoadEntry(load.Id, cancellationToken)),
            _ => throw new ArgumentOutOfRangeException(nameof(effect), effect, ErrorMessage.UnknownReaderEffect),
        };
    }
}
