using Gamebook.Domain;

namespace Gamebook.Application;

public sealed class ReaderController
{
    private readonly ReaderEffectRunner _effectRunner;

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

        var originalState = State;
        var nextEffect = Dispatch(message);

        try
        {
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

        return State;
    }

    private Option<ReaderEffect> Dispatch(ReaderMessage message)
    {
        var update = ReaderReducer.Update(State, message);
        State = update.State;
        return update.Effect;
    }
}
