using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Gamebook.Application.Authoring.Characters;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Playtesting;
using Gamebook.Editor.Preview;
using Gamebook.Editor.TargetSelection;
using Gamebook.Editor.Validation;
using Gamebook.UI.Dialogs;
using Humanizer;

namespace Gamebook.Editor.Dialogs;

public sealed class DialogService : IDialogService
{
    private readonly IEditorDialogFactory factory;

    public DialogService(IEditorDialogFactory? factory = null)
    {
        this.factory = factory ?? new EditorDialogFactory();
    }

    public Task ShowErrorAsync(string message, CancellationToken cancellationToken = default) =>
        factory.Create<EditorErrorDialog>().ShowAsync(MainWindowOwner(), message, cancellationToken);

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

    public Task<bool> ConfirmDeleteEntryAsync(Window? owner, EntryId entryId, CancellationToken cancellationToken = default)
    {
        if (owner is null || !owner.IsVisible)
        {
            return Task.FromResult(false);
        }

        var dialog = factory.CreateConfirmation(new ConfirmationRequest(
            "Delete entry",
            $"Delete entry {FormatEntryId(entryId)}? This cannot be undone.",
            "Delete",
            "Cancel",
            ConfirmationDefaultAction.Cancel));
        return dialog.ShowDialogAsync(owner, cancellationToken);
    }

    public Task<bool> ConfirmRenameCharacterAsync(
        CharacterName from,
        CharacterName to,
        int lineCount,
        CancellationToken cancellationToken = default) =>
        ConfirmOnMainWindowAsync(
            new ConfirmationRequest(
                "Rename character",
                $"Rename '{from.Value}' to '{to.Value}'? {"line".ToQuantity(lineCount)} will be updated.",
                "Rename",
                "Cancel",
                ConfirmationDefaultAction.Confirm),
            cancellationToken);

    public Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, int lineCount, CancellationToken cancellationToken = default) =>
        ConfirmOnMainWindowAsync(
            new ConfirmationRequest(
                "Delete character",
                $"Delete '{name.Value}'? {"line".ToQuantity(lineCount)} {(lineCount == 1 ? "uses" : "use")} this character and will no longer be coloured. This cannot be undone.",
                "Delete",
                "Cancel",
                ConfirmationDefaultAction.Cancel),
            cancellationToken);

    public Task<bool> ConfirmRenameCharacterAsync(CharacterReferenceRename rename, CharacterUsageCounts usage, CancellationToken cancellationToken = default) =>
        ConfirmOnMainWindowAsync(
            new ConfirmationRequest(
                "Rename character",
                $"Rename '{rename.From.Value}' to '{rename.To.Value}'? {FormatUsageCounts(usage)} will be updated. Ordinary narration is unchanged.",
                "Rename",
                "Cancel",
                ConfirmationDefaultAction.Confirm),
            cancellationToken);

    public Task<bool> ConfirmDeleteCharacterAsync(CharacterName name, CharacterUsageCounts usage, CancellationToken cancellationToken = default) =>
        ConfirmOnMainWindowAsync(
            new ConfirmationRequest(
                "Delete character",
                $"Delete '{name.Value}'? {FormatUsageCounts(usage)} will refer to an undefined character. Story text is retained. This cannot be undone.",
                "Delete",
                "Cancel",
                ConfirmationDefaultAction.Cancel),
            cancellationToken);

    public Task<EntryId?> ShowInboundReferencesAsync(
        Window? owner,
        EntryHasInboundReferences blocked,
        CancellationToken cancellationToken = default)
    {
        if (owner is null || !owner.IsVisible)
        {
            return Task.FromResult<EntryId?>(null);
        }

        return factory.CreateInboundReferences(blocked).ShowDialogAsync(owner, cancellationToken);
    }

    public async Task<EntryId?> ShowPreviewAsync(Window? owner, EntryPreview preview, CancellationToken cancellationToken = default) =>
        (await ShowPreviewNavigationAsync(owner, preview, cancellationToken)).Match(
            intent => intent is EditorNavigationIntentBase.EditEntry edit ? (EntryId?)edit.Target : null,
            () => null);

    public Task<Domain.Foundation.Option<EditorNavigationIntentBase>> ShowPreviewNavigationAsync(Window? owner, EntryPreview preview, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(preview);

        return owner is null || !owner.IsVisible
            ? Task.FromResult(Domain.Foundation.Option<EditorNavigationIntentBase>.None())
            : factory.Create<EntryPreviewDialog>().ShowNavigationAsync(owner, preview, cancellationToken);
    }

    public Task<EntryId?> ShowPlaytestAsync(Window? owner, PlaytestViewModel playtest, CancellationToken cancellationToken = default) =>
        owner is { IsVisible: true }
            ? factory.Create<PlaytestDialog>().ShowAsync(owner, playtest, cancellationToken)
            : Task.FromResult<EntryId?>(null);

    public Task<Domain.Foundation.Option<EditorNavigationIntentBase>> ShowPlaytestNavigationAsync(Window? owner, PlaytestViewModel playtest, CancellationToken cancellationToken = default) =>
        owner is { IsVisible: true }
            ? factory.Create<PlaytestDialog>().ShowNavigationAsync(owner, playtest, cancellationToken)
            : Task.FromResult(Domain.Foundation.Option<EditorNavigationIntentBase>.None());

    public Task<TargetPickerDialogResult?> SelectTargetAsync(Window? owner, TargetPickerViewModel picker, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (owner is not { IsVisible: true })
        {
            return Task.FromResult<TargetPickerDialogResult?>(null);
        }

        var dialog = factory.Create<TargetPickerDialog>();
        dialog.DataContext = picker;
        return dialog.ShowDialogAsync(owner, cancellationToken);
    }

    public Task<SavedContentDecision> ConfirmValidationScopeAsync(Window? owner, CancellationToken cancellationToken = default) =>
        owner is { IsVisible: true }
            ? factory.Create<ValidationScopeDialog>().ShowAsync(owner, cancellationToken)
            : Task.FromResult(SavedContentDecision.Cancel);

    public Task<SavedContentDecision> ConfirmPlaytestScopeAsync(Window? owner, CancellationToken cancellationToken = default)
    {
        if (owner is not { IsVisible: true })
        {
            return Task.FromResult(SavedContentDecision.Cancel);
        }

        var dialog = factory.Create<ValidationScopeDialog>();
        dialog.SetAction("Playtest");
        return dialog.ShowAsync(owner, cancellationToken);
    }

    public async Task<EntryId?> SelectValidationStartEntryAsync(
        Window? owner,
        TargetPickerViewModel picker,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(picker);

        if (owner is null || !owner.IsVisible)
        {
            return null;
        }

        var dialog = factory.Create<TargetPickerDialog>();
        dialog.Title = "Select and save the book's start entry";
        dialog.DataContext = picker;
        var selection = await dialog.ShowDialogAsync(owner, cancellationToken);
        return selection?.EntryId;
    }

    public Task<EntryId?> ShowValidationResultsAsync(
        Window? owner,
        ValidationResultsViewModel results,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(results);

        return owner is null || !owner.IsVisible
            ? Task.FromResult<EntryId?>(null)
            : ShowValidationResultsDialogAsync(owner, results, cancellationToken);
    }

    public Task<UnsavedChangesDecision> ConfirmUnsavedChangesAsync(Window? owner, string entryDescription, CancellationToken cancellationToken = default) =>
        factory.Create<DraftDecisionDialog>().ShowAsync(
            owner,
            new DraftDecisionRequest(
                "Unsaved changes",
                $"{entryDescription} has unsaved changes.",
                "Save",
                "Discard"),
            cancellationToken);

    public Task<UnsavedChangesDecision> ConfirmPendingColourAsync(Window? owner, CharacterName name, CancellationToken cancellationToken = default) =>
        factory.Create<DraftDecisionDialog>().ShowAsync(
            owner,
            new DraftDecisionRequest(
                "Unapplied colour",
                $"Apply the pending colour for '{name.Value}' before leaving?",
                "Apply colour",
                "Discard colour"),
            cancellationToken);

    public async Task<bool> ConfirmDiscardDraftAsync(Window? owner, CancellationToken cancellationToken = default) =>
        await factory.Create<DraftDecisionDialog>().ShowAsync(
            owner,
            new DraftDecisionRequest(
                "Discard draft",
                "Discard unsaved draft changes?",
                "Save",
                "Discard",
                SaveVisibility.Hide),
            cancellationToken) == UnsavedChangesDecision.Discard;

    private static Window? MainWindowOwner() =>
        (Avalonia.Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    private static string FormatUsageCounts(CharacterUsageCounts usage) =>
        $"{"speaker line".ToQuantity(usage.SpeakerLines)} and {"inline mention".ToQuantity(usage.Mentions)}";

    private static string FormatEntryId(EntryId id) =>
        $"{id.Act.Value} / {id.Chapter.Value} / {id.Scene.Value} / {id.Code.Value}";

    private Task<EntryId?> ShowValidationResultsDialogAsync(Window owner, ValidationResultsViewModel results, CancellationToken cancellationToken = default)
    {
        var dialog = factory.Create<ValidationResultsView>();
        dialog.DataContext = results;
        return dialog.ShowDialogAsync(owner, cancellationToken);
    }

    private Task<bool> ConfirmOnMainWindowAsync(
        ConfirmationRequest request,
        CancellationToken cancellationToken = default)
    {
        var owner = MainWindowOwner();
        return owner is null || !owner.IsVisible
            ? Task.FromResult(false)
            : factory.CreateConfirmation(request).ShowDialogAsync(owner, cancellationToken);
    }
}
