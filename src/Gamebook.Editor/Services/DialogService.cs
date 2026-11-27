using System.Collections.Immutable;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Gamebook.Application.Authoring;
using Gamebook.Domain;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;
using Gamebook.Editor.Views;
using Gamebook.UI.Dialogs;

namespace Gamebook.Editor.Services;

public sealed class DialogService : IDialogService
{
    private readonly IEditorDialogFactory factory;

    public DialogService(IEditorDialogFactory? factory = null)
    {
        this.factory = factory ?? new EditorDialogFactory();
    }

    public Task ShowErrorAsync(string message, CancellationToken ct) =>
        factory.Create<EditorErrorDialog>().ShowAsync(MainWindowOwner(), message, ct);

    public void ShowProseHelp(Window owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (owner.OwnedWindows.OfType<ProseHelpDialog>().FirstOrDefault() is { } existing)
        {
            existing.Activate();
            return;
        }

        var dialog = factory.Create<ProseHelpDialog>();
        dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
        dialog.Show(owner);
    }

    public Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken ct)
    {
        if (owner is null || !owner.IsVisible)
        {
            return Task.FromResult(false);
        }

        var dialog = factory.CreateConfirmation(
            "Delete entry",
            $"Delete entry {FormatEntryId(entryId)}? This cannot be undone.",
            "Delete",
            ConfirmationDefaultAction.Cancel);
        return dialog.ShowDialogAsync(owner, ct);
    }

    public Task<bool> ConfirmRenameCharacterAsync(
        CharacterName from,
        CharacterName to,
        int lineCount,
        CancellationToken ct) =>
        ConfirmOnMainWindowAsync(
            "Rename character",
            $"Rename '{from.Value}' to '{to.Value}'? {FormatLineCount(lineCount)} will be updated.",
            "Rename",
            ConfirmationDefaultAction.Confirm,
            ct);

    public Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, int lineCount, CancellationToken ct) =>
        ConfirmOnMainWindowAsync(
            "Delete character",
            $"Delete '{name.Value}'? {FormatLineCount(lineCount)} use this character and will no longer be coloured. This cannot be undone.",
            "Delete",
            ConfirmationDefaultAction.Cancel,
            ct);

    public Task<bool> ConfirmRenameCharacterAsync(CharacterName from, CharacterName to, CharacterUsageCounts usage, CancellationToken ct) =>
        ConfirmOnMainWindowAsync(
            "Rename character",
            $"Rename '{from.Value}' to '{to.Value}'? {usage.SpeakerLines} speaker lines and {usage.Mentions} inline mentions will be updated. Ordinary narration is unchanged.",
            "Rename",
            ConfirmationDefaultAction.Confirm,
            ct);

    public Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, CharacterUsageCounts usage, CancellationToken ct) =>
        ConfirmOnMainWindowAsync(
            "Delete character",
            $"Delete '{name.Value}'? {usage.SpeakerLines} speaker lines and {usage.Mentions} inline mentions will refer to an undefined character. Story text is retained. This cannot be undone.",
            "Delete",
            ConfirmationDefaultAction.Cancel,
            ct);

    public Task<EntryId?> ShowInboundReferencesAsync(
        Window? owner,
        EntryId targetEntryId,
        ImmutableArray<EntryReference> references,
        CancellationToken ct)
    {
        if (owner is null || !owner.IsVisible)
        {
            return Task.FromResult<EntryId?>(null);
        }

        return factory.CreateInboundReferences(targetEntryId, references).ShowDialogAsync(owner, ct);
    }

    public async Task<EntryId?> ShowPreviewAsync(Window? owner, EntryPreview preview, CancellationToken ct) =>
        (await ShowPreviewNavigationAsync(owner, preview, ct)).Match(
            intent => intent is EditorNavigationIntent.EditEntry edit ? (EntryId?)edit.Target : null,
            () => null);

    public Task<Gamebook.Domain.Foundation.Option<EditorNavigationIntent>> ShowPreviewNavigationAsync(Window? owner, EntryPreview preview, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(preview);

        return owner is null || !owner.IsVisible
            ? Task.FromResult(Gamebook.Domain.Foundation.Option<EditorNavigationIntent>.None())
            : factory.Create<EntryPreviewDialog>().ShowNavigationAsync(owner, preview, ct);
    }

    public Task<EntryId?> ShowPlaytestAsync(Window? owner, PlaytestViewModel playtest, CancellationToken ct) =>
        owner is { IsVisible: true }
            ? factory.Create<PlaytestDialog>().ShowAsync(owner, playtest, ct)
            : Task.FromResult<EntryId?>(null);

    public Task<Gamebook.Domain.Foundation.Option<EditorNavigationIntent>> ShowPlaytestNavigationAsync(Window? owner, PlaytestViewModel playtest, CancellationToken ct) =>
        owner is { IsVisible: true }
            ? factory.Create<PlaytestDialog>().ShowNavigationAsync(owner, playtest, ct)
            : Task.FromResult(Gamebook.Domain.Foundation.Option<EditorNavigationIntent>.None());

    public Task<TargetPickerDialogResult?> SelectTargetAsync(Window? owner, TargetPickerViewModel picker, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (owner is not { IsVisible: true })
        {
            return Task.FromResult<TargetPickerDialogResult?>(null);
        }

        var dialog = factory.Create<TargetPickerDialog>();
        dialog.DataContext = picker;
        return dialog.ShowDialogAsync(owner, ct);
    }

    public Task<SavedContentDecision> ConfirmValidationScopeAsync(Window? owner, CancellationToken ct) =>
        owner is { IsVisible: true }
            ? factory.Create<ValidationScopeDialog>().ShowAsync(owner, ct)
            : Task.FromResult(SavedContentDecision.Cancel);

    public Task<SavedContentDecision> ConfirmPlaytestScopeAsync(Window? owner, CancellationToken ct)
    {
        if (owner is not { IsVisible: true })
        {
            return Task.FromResult(SavedContentDecision.Cancel);
        }

        var dialog = factory.Create<ValidationScopeDialog>();
        dialog.SetAction("Playtest");
        return dialog.ShowAsync(owner, ct);
    }

    public async Task<EntryId?> SelectValidationStartEntryAsync(
        Window? owner,
        TargetPickerViewModel picker,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(picker);

        if (owner is null || !owner.IsVisible)
        {
            return null;
        }

        var dialog = factory.Create<TargetPickerDialog>();
        dialog.Title = "Select and save the book's start entry";
        dialog.DataContext = picker;
        var selection = await dialog.ShowDialogAsync(owner, ct);
        return selection?.EntryId;
    }

    public Task<EntryId?> ShowValidationResultsAsync(
        Window? owner,
        ValidationResultsViewModel results,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(results);

        return owner is null || !owner.IsVisible
            ? Task.FromResult<EntryId?>(null)
            : ShowValidationResultsDialogAsync(owner, results, ct);
    }

    public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, string entryDescription, CancellationToken ct) =>
        factory.Create<DraftDecisionDialog>().ShowAsync(
            owner,
            new DraftDecisionRequest(
                "Unsaved changes",
                $"{entryDescription} has unsaved changes.",
                "Save",
                "Discard"),
            ct);

    public Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken ct) =>
        factory.Create<DraftDecisionDialog>().ShowAsync(
            owner,
            new DraftDecisionRequest(
                "Unapplied colour",
                $"Apply the pending colour for '{name.Value}' before leaving?",
                "Apply colour",
                "Discard colour"),
            ct);

    public async Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken ct) =>
        await factory.Create<DraftDecisionDialog>().ShowAsync(
            owner,
            new DraftDecisionRequest(
                "Discard draft",
                "Discard unsaved draft changes?",
                "Save",
                "Discard",
                SaveVisibility.Hide),
            ct) == UnsavedChangesDecision.Discard;

    private static Window? MainWindowOwner() =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    private static string FormatLineCount(int lineCount) =>
        lineCount == 1 ? "1 line" : $"{lineCount} lines";

    private static string FormatEntryId(EntryId id) =>
        $"{id.Act.Value} / {id.Chapter.Value} / {id.Scene.Value} / {id.Code.Value}";

    private Task<EntryId?> ShowValidationResultsDialogAsync(Window owner, ValidationResultsViewModel results, CancellationToken ct)
    {
        var dialog = factory.Create<ValidationResultsView>();
        dialog.DataContext = results;
        return dialog.ShowDialogAsync(owner, ct);
    }

    private Task<bool> ConfirmOnMainWindowAsync(
        string title,
        string message,
        string confirmationText,
        ConfirmationDefaultAction defaultAction,
        CancellationToken ct)
    {
        var owner = MainWindowOwner();
        return owner is null || !owner.IsVisible
            ? Task.FromResult(false)
            : factory.CreateConfirmation(title, message, confirmationText, defaultAction).ShowDialogAsync(owner, ct);
    }
}
