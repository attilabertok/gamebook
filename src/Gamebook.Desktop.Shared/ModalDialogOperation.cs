namespace Gamebook.Desktop.Shared;

public static class ModalDialogOperation
{
    public static Task<TResult> AwaitResultAsync<TResult>(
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

        var completion = new TaskCompletionSource<TResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var state = new CancellationAwareDialogState<TResult>(dialogTask, completion, requestClose, ct);

        state.Registration = ct.Register(
            static stateObject => ((CancellationAwareDialogState<TResult>)stateObject!).Cancel(),
            state);

        dialogTask.ContinueWith(
            static (task, stateObject) =>
            {
                var state = (CancellationAwareDialogState<TResult>)stateObject!;
                state.Registration.Dispose();

                if (state.IsCancellationRequested)
                {
                    _ = task.Exception;
                    state.Completion.TrySetCanceled(state.CancellationToken);
                    return;
                }

                if (task.IsFaulted)
                {
                    state.Completion.TrySetException(task.Exception!.InnerExceptions);
                    return;
                }

                if (task.IsCanceled)
                {
                    state.Completion.TrySetCanceled();
                    return;
                }

                state.Completion.TrySetResult(task.Result);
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
        private int cancellationRequested;

        public Task<TResult> DialogTask { get; } = dialogTask;

        public TaskCompletionSource<TResult> Completion { get; } = completion;

        public Action RequestClose { get; } = requestClose;

        public CancellationToken CancellationToken { get; } = cancellationToken;

        public CancellationTokenRegistration Registration { get; set; }

        public bool IsCancellationRequested =>
            Volatile.Read(ref cancellationRequested) != 0;

        public void Cancel()
        {
            if (!DialogTask.IsCompleted
                && Interlocked.CompareExchange(ref cancellationRequested, 1, 0) == 0)
            {
                RequestClose();
            }
        }
    }
}
