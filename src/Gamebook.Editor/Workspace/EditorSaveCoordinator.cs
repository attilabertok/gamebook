using Gamebook.Editor.Entries;
using Gamebook.UI.Windowing;

namespace Gamebook.Editor.Workspace;

internal sealed class EditorSaveCoordinator
{
    private readonly SemaphoreSlim saveGate = new(1, 1);
    private readonly IWindowOperationLifetime windowOperationLifetime;
    private readonly UiOperationGuard uiOperationGuard;

    public EditorSaveCoordinator(IWindowOperationLifetime windowOperationLifetime, UiOperationGuard uiOperationGuard)
    {
        this.windowOperationLifetime = windowOperationLifetime ?? throw new ArgumentNullException(nameof(windowOperationLifetime));
        this.uiOperationGuard = uiOperationGuard ?? throw new ArgumentNullException(nameof(uiOperationGuard));
    }

    public async Task SaveAsync(
        EntryEditorViewModel editor,
        Func<bool> canEditEntry,
        Func<CancellationToken, Task> saveAndFollowUpAsync)
    {
        ArgumentNullException.ThrowIfNull(editor);
        ArgumentNullException.ThrowIfNull(canEditEntry);
        ArgumentNullException.ThrowIfNull(saveAndFollowUpAsync);

        if (!canEditEntry())
        {
            return;
        }

        using var editingLock = editor.DisableEditing();

        try
        {
            await windowOperationLifetime.TrackAsync(
                async cancellationToken =>
                {
                    var saveLockAcquired = false;
                    try
                    {
                        await saveGate.WaitAsync(cancellationToken);
                        saveLockAcquired = true;
                        await uiOperationGuard.RunAsync(
                            saveAndFollowUpAsync,
                            operationName: "SaveEntryAsync",
                            cancellationToken: cancellationToken);
                    }
                    finally
                    {
                        if (saveLockAcquired)
                        {
                            saveGate.Release();
                        }
                    }
                });
        }
        catch (OperationCanceledException) when (windowOperationLifetime.IsShutdownRequested)
        {
        }
    }
}
