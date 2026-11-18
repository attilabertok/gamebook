using Avalonia.Controls;
using Gamebook.Domain.Foundation;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Services;

public sealed class EditorAuthoringActions(MainWindowViewModel model, IDialogService dialogs)
{
    public async Task<Option<EditorNavigationIntent>> PreviewAsync(Window owner, CancellationToken ct) =>
        await dialogs.ShowPreviewNavigationAsync(owner, await model.EntryEditor.CreatePreviewAsync(ct), ct);

    public async Task<Option<EditorNavigationIntent>> ValidateAsync(Window owner, CancellationToken ct)
    {
        var initialState = model.CurrentDraftState;
        var results = await SavedContentWorkflow.RunAsync(
            initialState,
            decisionCt => dialogs.ConfirmValidationScopeAsync(owner, decisionCt),
            model.SaveAsync,
            validationCt => model.ValidateGamebookAsync(
                (picker, pickerCt) => dialogs.SelectValidationStartEntryAsync(owner, picker, pickerCt),
                validationCt),
            ct);
        return await results.Match(
            report => report is null
                ? Task.FromResult(Option<EditorNavigationIntent>.None())
                : ShowValidationReportAsync(owner, report, initialState, ct),
            () => Task.FromResult(Option<EditorNavigationIntent>.None()));
    }

    public async Task<Option<EditorNavigationIntent>> PlaytestAsync(Window owner, CancellationToken ct)
    {
        var scope = await SavedContentWorkflow.RunAsync(
            PlaytestDraftState(),
            decisionCt => dialogs.ConfirmPlaytestScopeAsync(owner, decisionCt),
            model.SaveAsync,
            model.CreatePlaytestAsync,
            ct);
        return await scope.Match(
            result => result.Match(
                playtest => StartPlaytestAsync(owner, playtest, ct),
                error => ReportErrorAsync(error.ToString() ?? "Could not load saved story.", ct)),
            () => Task.FromResult(Option<EditorNavigationIntent>.None()));
    }

    private async Task<Option<EditorNavigationIntent>> ShowValidationReportAsync(
        Window owner,
        ValidationResultsViewModel report,
        DraftState initialState,
        CancellationToken ct)
    {
        var contentScope = initialState == DraftState.Unsaved && model.CurrentDraftState == DraftState.Unsaved
            ? ValidationContentScope.SavedContentExcludingDraft
            : ValidationContentScope.SavedContent;
        var target = await dialogs.ShowValidationResultsAsync(owner, report.WithContext(model.BookDisplayName, contentScope), ct);
        return target is { } id
            ? Option<EditorNavigationIntent>.Some(new EditorNavigationIntent.EditEntry(id))
            : Option<EditorNavigationIntent>.None();
    }

    private async Task<Option<EditorNavigationIntent>> StartPlaytestAsync(Window owner, PlaytestViewModel playtest, CancellationToken ct)
    {
        if (model.EntryEditor.CurrentEntryId is not { } start)
        {
            return await ReportErrorAsync("Save this new entry before playtesting it.", ct);
        }

        return await playtest.StartAsync(start, ct)
            ? await dialogs.ShowPlaytestNavigationAsync(owner, playtest, ct)
            : await ReportErrorAsync(playtest.ErrorMessage, ct);
    }

    private async Task<Option<EditorNavigationIntent>> ReportErrorAsync(string message, CancellationToken ct)
    {
        await dialogs.ShowErrorAsync(message, ct);
        return Option<EditorNavigationIntent>.None();
    }

    private DraftState PlaytestDraftState() =>
        model.CurrentDraftState == DraftState.Unsaved || !model.EntryEditor.IsExistingEntry
            ? DraftState.Unsaved
            : DraftState.Clean;
}
