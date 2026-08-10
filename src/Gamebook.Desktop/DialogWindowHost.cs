using System.Threading;

namespace Gamebook.Desktop;

internal static class DialogWindowHost
{
    public static async Task<TResult> ShowDialogAsync<TResult>(Window dialog, Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(owner);

        return await AwaitDialogResultAsync(
            dialog.ShowDialog<TResult>(owner),
            () => dialog.Close(default(TResult)),
            ct);
    }

    public static async Task ShowMessageAsync(Window dialog, Window? owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);

        await using var registration = ct.Register(dialog.Close);

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            await dialog.ShowDialog(owner);
            return;
        }

        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        dialog.Closed += OnClosed;
        dialog.Show();
        await closed.Task.WaitAsync(ct);
        return;

        void OnClosed(object? sender, EventArgs args)
        {
            dialog.Closed -= OnClosed;
            closed.TrySetResult();
        }
    }

    public static async Task<bool> ShowConfirmationAsync(
        Window dialog,
        Window? owner,
        Func<bool> getResult,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(getResult);

        if (owner is not null && owner.IsVisible)
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            return await AwaitDialogResultAsync(
                dialog.ShowDialog<bool>(owner),
                () => dialog.Close(false),
                ct);
        }

        await using var registration = ct.Register(dialog.Close);
        dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        dialog.Closed += OnClosed;
        dialog.Show();
        await closed.Task.WaitAsync(ct);
        return getResult();

        void OnClosed(object? sender, EventArgs args)
        {
            dialog.Closed -= OnClosed;
            closed.TrySetResult();
        }
    }

    internal static Task<TResult> AwaitDialogResultAsync<TResult>(
        Task<TResult> dialogTask,
        Action requestClose,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialogTask);
        ArgumentNullException.ThrowIfNull(requestClose);

        if (!ct.CanBeCanceled || dialogTask.IsCompleted)
        {
            return dialogTask;
        }

        var completion = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var state = new CancellationAwareDialogState<TResult>(dialogTask, completion, requestClose, ct);

        state.Registration = ct.Register(
            static stateObject => ((CancellationAwareDialogState<TResult>)stateObject!).Cancel(),
            state);

        dialogTask.ContinueWith(
            static (task, stateObject) =>
            {
                var state = (CancellationAwareDialogState<TResult>)stateObject!;
                state.Registration.Dispose();

                var completionState = task.IsFaulted
                    ? DialogCompletionState.Faulted
                    : task.IsCanceled
                        ? DialogCompletionState.Canceled
                        : DialogCompletionState.Succeeded;

                if (!state.TryComplete())
                {
                    _ = task.Exception;
                    return;
                }

                switch (completionState)
                {
                    case DialogCompletionState.Faulted:
                        state.Completion.TrySetException(task.Exception!.InnerExceptions);
                        return;
                    case DialogCompletionState.Canceled:
                        state.Completion.TrySetCanceled();
                        return;
                    case DialogCompletionState.Succeeded:
                    default:
                        state.Completion.TrySetResult(task.Result);
                        break;
                }
            },
            state,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

        return completion.Task;
    }

    private sealed class CancellationAwareDialogState<TResult>(
        Task<TResult> dialogTask,
        TaskCompletionSource<TResult> completion,
        Action requestClose,
        CancellationToken cancellationToken)
    {
        private int completionGate;

        public Task<TResult> DialogTask { get; } = dialogTask;

        public TaskCompletionSource<TResult> Completion { get; } = completion;

        public Action RequestClose { get; } = requestClose;

        public CancellationToken CancellationToken { get; } = cancellationToken;

        public CancellationTokenRegistration Registration { get; set; }

        public bool TryComplete() =>
            Interlocked.CompareExchange(ref completionGate, 1, 0) == 0;

        public void Cancel()
        {
            if (DialogTask.IsCompleted || !TryComplete())
            {
                return;
            }

            try
            {
                RequestClose();
            }
            finally
            {
                Completion.TrySetCanceled(CancellationToken);
            }
        }
    }

    private enum DialogCompletionState
    {
        Succeeded,
        Faulted,
        Canceled
    }
}
