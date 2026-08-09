using Gamebook.Domain;

namespace Gamebook.Application;

public sealed class ReaderController
{
    private readonly ReaderEffectRunner _effectRunner;
    private readonly SemaphoreSlim _dispatchLock = new(1, 1);

    public ReaderController(IEntrySource entrySource)
        : this(new ReaderEffectRunner(entrySource))
    {
    }

    public ReaderController(ReaderEffectRunner effectRunner)
    {
        _effectRunner = effectRunner ?? throw new ArgumentNullException(nameof(effectRunner));
    }

    public ReaderState State { get; private set; } = ReaderState.Empty;

    public async Task<ReaderState> DispatchAsync(ReaderMessage message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var waitedForDispatch = await WaitForDispatchAsync(ct);

        try
        {
            if (waitedForDispatch)
            {
                ct.ThrowIfCancellationRequested();
            }

            var originalState = State;

            try
            {
                var nextEffect = Dispatch(message);

                while (nextEffect.Match<ReaderEffect?>(some => some, static () => null) is { } effect)
                {
                    var completion = await _effectRunner.RunAsync(effect, ct);
                    nextEffect = Dispatch(completion);
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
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
            _dispatchLock.Release();
        }
    }

    private Option<ReaderEffect> Dispatch(ReaderMessage message)
    {
        var update = ReaderReducer.Update(State, message);
        State = update.State;
        return update.Effect;
    }

    private async Task<bool> WaitForDispatchAsync(CancellationToken ct)
    {
        if (await _dispatchLock.WaitAsync(0))
        {
            return false;
        }

        await _dispatchLock.WaitAsync(ct);
        return true;
    }
}
