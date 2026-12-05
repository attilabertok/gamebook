using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Domain.Foundation;

namespace Gamebook.Editor.Characters;

internal sealed class CharacterReferenceLoadCoordinator
{
    private readonly Func<CancellationToken, Task<Result<CharacterReferenceIndex, EditorErrorBase>>> loadReferences;
    private readonly Action stateChanged;
    private readonly Action<EditorErrorBase> reportFailure;
    private long referenceVersion;
    private long loadedReferenceVersion = -1;

    public CharacterReferenceLoadCoordinator(
        Func<CancellationToken, Task<Result<CharacterReferenceIndex, EditorErrorBase>>> loadReferences,
        Action stateChanged,
        Action<EditorErrorBase> reportFailure)
    {
        this.loadReferences = loadReferences ?? throw new ArgumentNullException(nameof(loadReferences));
        this.stateChanged = stateChanged ?? throw new ArgumentNullException(nameof(stateChanged));
        this.reportFailure = reportFailure ?? throw new ArgumentNullException(nameof(reportFailure));
    }

    public CharacterReferenceIndex Index { get; private set; } = CharacterReferenceIndex.Empty;

    public ReferenceLoadState State { get; private set; }

    public bool IsStale => referenceVersion != loadedReferenceVersion;

    public void Invalidate()
    {
        Interlocked.Increment(ref referenceVersion);
    }

    public async Task<bool> LoadAsync(CancellationToken cancellationToken = default)
    {
        State = ReferenceLoadState.Loading;
        stateChanged();
        try
        {
            var version = Volatile.Read(ref referenceVersion);
            var result = await loadReferences(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return result.Match(
                index =>
                {
                    if (version != Volatile.Read(ref referenceVersion))
                    {
                        State = ReferenceLoadState.NotLoaded;
                        stateChanged();
                        return false;
                    }

                    Index = index;
                    loadedReferenceVersion = version;
                    State = ReferenceLoadState.Ready;
                    stateChanged();
                    return true;
                },
                error =>
                {
                    reportFailure(error);
                    State = ReferenceLoadState.Failed;
                    stateChanged();
                    return false;
                });
        }
        finally
        {
            if (State == ReferenceLoadState.Loading)
            {
                State = ReferenceLoadState.NotLoaded;
                stateChanged();
            }
        }
    }
}
