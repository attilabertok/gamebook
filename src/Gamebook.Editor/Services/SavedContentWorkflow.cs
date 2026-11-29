using Gamebook.Domain.Foundation;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Services;

public static class SavedContentWorkflow
{
    public static async Task<Option<T>> RunAsync<T>(
        DraftState draftState,
        Func<CancellationToken, Task<SavedContentDecision>> requestDecision,
        Func<CancellationToken, Task<bool>> save,
        Func<CancellationToken, Task<T>> continueWithSavedContent,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var decision = draftState == DraftState.Unsaved
            ? await requestDecision(cancellationToken)
            : SavedContentDecision.UseSavedVersion;
        var proceed = decision switch
        {
            SavedContentDecision.UseSavedVersion => true,
            SavedContentDecision.SaveAndContinue => await save(cancellationToken),
            _ => false,
        };
        cancellationToken.ThrowIfCancellationRequested();
        if (!proceed)
        {
            return Option<T>.None();
        }

        var result = await continueWithSavedContent(cancellationToken);
        return result is null ? Option<T>.None() : Option<T>.Some(result);
    }
}
