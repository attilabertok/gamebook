using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Views;

public partial class TargetPickerDialog : Window
{
    public TargetPickerDialog()
    {
        InitializeComponent();
    }

    private void SelectButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TargetPickerViewModel { SelectedEntryId: { } entryId })
        {
            Close(new TargetPickerDialogResult(entryId, CreatePlaceholder: false));
        }
    }

    private void CreatePlaceholderButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is TargetPickerViewModel viewModel
            && viewModel.TryGetPlaceholderTarget(out var entryId))
        {
            Close(new TargetPickerDialogResult(entryId, CreatePlaceholder: true));
        }
    }

    private void CancelButton_Click(object? sender, RoutedEventArgs e) => Close();

    internal Task<TargetPickerDialogResult?> ShowDialogAsync(Window owner, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ct.ThrowIfCancellationRequested();

        return AwaitResultAsync(
            ShowDialog<TargetPickerDialogResult?>(owner),
            () => Dispatcher.UIThread.Post(() => Close()),
            ct);
    }

    internal static Task<TargetPickerDialogResult?> AwaitResultAsync(
        Task<TargetPickerDialogResult?> dialogTask,
        Action requestClose,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(dialogTask);
        ArgumentNullException.ThrowIfNull(requestClose);

        if (!ct.CanBeCanceled || dialogTask.IsCompleted)
        {
            return dialogTask;
        }

        var completion = new TaskCompletionSource<TargetPickerDialogResult?>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var state = new CancellationAwareDialogState(dialogTask, completion, requestClose, ct);

        state.Registration = ct.Register(
            static stateObject => ((CancellationAwareDialogState)stateObject!).Cancel(),
            state);

        dialogTask.ContinueWith(
            static (task, stateObject) =>
            {
                var state = (CancellationAwareDialogState)stateObject!;
                state.Registration.Dispose();

                if (!state.TryComplete())
                {
                    _ = task.Exception;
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

    private sealed class CancellationAwareDialogState(
        Task<TargetPickerDialogResult?> dialogTask,
        TaskCompletionSource<TargetPickerDialogResult?> completion,
        Action requestClose,
        CancellationToken cancellationToken)
    {
        private int _completionGate;

        public Task<TargetPickerDialogResult?> DialogTask { get; } = dialogTask;

        public TaskCompletionSource<TargetPickerDialogResult?> Completion { get; } = completion;

        public Action RequestClose { get; } = requestClose;

        public CancellationToken CancellationToken { get; } = cancellationToken;

        public CancellationTokenRegistration Registration { get; set; }

        public bool TryComplete() =>
            Interlocked.CompareExchange(ref _completionGate, 1, 0) == 0;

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
}

public sealed record TargetPickerDialogResult(
    Gamebook.Domain.EntryId EntryId,
    bool CreatePlaceholder);
