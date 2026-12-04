using Gamebook.Domain.Foundation;
using Gamebook.Domain.Reading;
using Gamebook.Domain.Reading.Effects;
using Gamebook.Domain.Reading.Messages;

namespace Gamebook.Application.Reading;

public sealed class ReaderController(ReaderEffectRunner effectRunner)
{
    private readonly ReaderEffectRunner effectRunner = effectRunner ?? throw new ArgumentNullException(nameof(effectRunner));
    private readonly SemaphoreSlim dispatchLock = new(1, 1);

    public ReaderController(IEntrySource entrySource)
        : this(new ReaderEffectRunner(entrySource))
    {
    }

    public ReaderState State { get; private set; } = ReaderState.Empty;

    public async Task<ReaderState> DispatchAsync(ReaderMessageBase message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);

        _ = await WaitForDispatchAsync(cancellationToken);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var originalState = State;

            try
            {
                var nextEffect = Dispatch(message);

                while (nextEffect.Match<ReaderEffectBase?>(some => some, static () => null) is { } effect)
                {
                    var completion = await effectRunner.RunAsync(effect, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                    nextEffect = Dispatch(completion);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                State = originalState;
                throw;
            }
            catch
            {
                State = originalState;
                throw;
            }

            return State;
        }
        finally
        {
            dispatchLock.Release();
        }
    }

    private Option<ReaderEffectBase> Dispatch(ReaderMessageBase message)
    {
        var update = ReaderReducer.Update(State, message);
        State = update.State;
        return update.Effect;
    }

    private async Task<bool> WaitForDispatchAsync(CancellationToken cancellationToken = default)
    {
        if (dispatchLock.Wait(0, CancellationToken.None))
        {
            return false;
        }

        await dispatchLock.WaitAsync(cancellationToken);
        return true;
    }
}
