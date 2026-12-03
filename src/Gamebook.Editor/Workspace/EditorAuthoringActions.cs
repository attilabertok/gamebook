using Avalonia.Controls;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.Validation;

namespace Gamebook.Editor.Workspace;

public sealed class EditorAuthoringActions(MainWindowViewModel model, IDialogService dialogs)
{
    public async Task<Option<EditorNavigationIntent>> PreviewAsync(Window owner, CancellationToken cancellationToken = default) =>
        await dialogs.ShowPreviewNavigationAsync(owner, await model.EntryEditor.CreatePreviewAsync(cancellationToken), cancellationToken);

    public async Task<Option<EditorNavigationIntent>> ValidateAsync(Window owner, CancellationToken cancellationToken = default)
    {
        var initialState = model.CurrentDraftState;
        var results = await SavedContentWorkflow.RunAsync(
            initialState,
            decisionCt => dialogs.ConfirmValidationScopeAsync(owner, decisionCt),
            model.SaveAsync,
            validationCt => model.ValidateGamebookAsync(
                (picker, pickerCt) => dialogs.SelectValidationStartEntryAsync(owner, picker, pickerCt),
                validationCt),
            cancellationToken);
        return await results.Match(
            report => report is null
                ? Task.FromResult(Option<EditorNavigationIntent>.None())
                : ShowValidationReportAsync(owner, report, initialState, cancellationToken),
            () => Task.FromResult(Option<EditorNavigationIntent>.None()));
    }

    public async Task<Option<EditorNavigationIntent>> PlaytestAsync(Window owner, CancellationToken cancellationToken = default)
    {
        var scope = await SavedContentWorkflow.RunAsync(
            PlaytestDraftState(),
            decisionCt => dialogs.ConfirmPlaytestScopeAsync(owner, decisionCt),
            model.SaveAsync,
            model.CreatePlaytestAsync,
            cancellationToken);
        return await scope.Match(
            result => result.Match(
                playtest => StartPlaytestAsync(owner, playtest, cancellationToken),
                error => ReportErrorAsync(error.ToString() ?? "Could not load saved story.", cancellationToken)),
            () => Task.FromResult(Option<EditorNavigationIntent>.None()));
    }

    private async Task<Option<EditorNavigationIntent>> ShowValidationReportAsync(
        Window owner,
        ValidationResultsViewModel report,
        DraftState initialState,
        CancellationToken cancellationToken = default)
    {
        var contentScope = initialState == DraftState.Unsaved && model.CurrentDraftState == DraftState.Unsaved
            ? ValidationContentScope.SavedContentExcludingDraft
            : ValidationContentScope.SavedContent;
        var target = await dialogs.ShowValidationResultsAsync(owner, report.WithContext(model.BookDisplayName, contentScope), cancellationToken);
        return target is { } id
            ? Option<EditorNavigationIntent>.Some(new EditorNavigationIntent.EditEntry(id))
            : Option<EditorNavigationIntent>.None();
    }

    private async Task<Option<EditorNavigationIntent>> StartPlaytestAsync(Window owner, PlaytestViewModel playtest, CancellationToken cancellationToken = default)
    {
        if (model.EntryEditor.CurrentEntryId is not { } start)
        {
            return await ReportErrorAsync("Save this new entry before playtesting it.", cancellationToken);
        }

        return await playtest.StartAsync(start, cancellationToken)
            ? await dialogs.ShowPlaytestNavigationAsync(owner, playtest, cancellationToken)
            : await ReportErrorAsync(playtest.ErrorMessage, cancellationToken);
    }

    private async Task<Option<EditorNavigationIntent>> ReportErrorAsync(string message, CancellationToken cancellationToken = default)
    {
        await dialogs.ShowErrorAsync(message, cancellationToken);
        return Option<EditorNavigationIntent>.None();
    }

    private DraftState PlaytestDraftState() =>
        model.CurrentDraftState == DraftState.Unsaved || !model.EntryEditor.IsExistingEntry
            ? DraftState.Unsaved
            : DraftState.Clean;
}
