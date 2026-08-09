using System.ComponentModel;
using System.Collections.Immutable;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Gamebook.Application;
using Gamebook.Desktop.ViewModels;
using Gamebook.Domain;
using Gamebook.Desktop.Views;

namespace Gamebook.Desktop;

public partial class MainWindow : Window
{
    private const string RestartPrompt = "Restart the game? Your current reading path will be cleared.";

    private readonly MainWindowViewModel _viewModel;
    private readonly IRestartConfirmationService _restartConfirmationService;
    private readonly UiOperationGuard _uiOperationGuard;

    public MainWindow()
        : this(
            new MainWindowViewModel(
                new ReaderController(new DesignTimeEntrySource()),
                new DesignTimeEntrySource(),
                new DesignTimeStartEntryStore()),
            new RestartConfirmationService(),
            new UiOperationGuard(new ErrorDialogService()))
    {
    }

    public MainWindow(
        MainWindowViewModel viewModel,
        IRestartConfirmationService restartConfirmationService,
        UiOperationGuard uiOperationGuard)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _restartConfirmationService = restartConfirmationService ?? throw new ArgumentNullException(nameof(restartConfirmationService));
        _uiOperationGuard = uiOperationGuard ?? throw new ArgumentNullException(nameof(uiOperationGuard));
        HomeCommand = new DelegateCommand(RestartFromHomeAsync, () => _viewModel.HasStarted && !_viewModel.IsBusy);

        InitializeComponent();
        DataContext = _viewModel;

        Opened += OnOpened;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    public ICommand HomeCommand { get; }

    protected override void OnClosed(EventArgs e)
    {
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        base.OnClosed(e);
    }

    private async Task RestartFromHomeAsync()
    {
        await _uiOperationGuard.RunAsync(
            ct => RestartFromHomeAsync(_restartConfirmationService, _viewModel.RestartAsync, this, RestartPrompt, ct),
            cancellationToken: CancellationToken.None);
    }

    internal static async Task RestartFromHomeAsync(
        IRestartConfirmationService restartConfirmationService,
        Func<CancellationToken, Task> restartAsync,
        Window? owner,
        string message,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(restartConfirmationService);
        ArgumentNullException.ThrowIfNull(restartAsync);
        ArgumentNullException.ThrowIfNull(message);

        if (await restartConfirmationService.ConfirmRestartAsync(owner, message, ct))
        {
            await restartAsync(ct);
        }
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;
        await _uiOperationGuard.RunAsync(
            async ct =>
            {
                var pickerViewModel = await _viewModel.CreateEntryPickerAsync(ct);
                var dialog = new EntryPickerDialog
                {
                    DataContext = pickerViewModel
                };

                var selectedEntryId = await dialog.ShowDialog<EntryId?>(this);

                if (selectedEntryId is not EntryId entryId)
                {
                    Close();
                    return;
                }

                await _viewModel.InitializeAsync(entryId, ct);
            },
            onFailure: ct =>
            {
                Close();
                return Task.CompletedTask;
            },
            cancellationToken: CancellationToken.None);
    }

    private async void ChoiceButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Choice choice })
        {
            await _uiOperationGuard.RunAsync(
                ct => _viewModel.FollowChoiceAsync(choice, ct),
                cancellationToken: CancellationToken.None);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(MainWindowViewModel.HasStarted) or nameof(MainWindowViewModel.IsBusy)
            && HomeCommand is DelegateCommand command)
        {
            command.RaiseCanExecuteChanged();
        }

        if (e.PropertyName == nameof(MainWindowViewModel.Transcript))
        {
            Dispatcher.UIThread.Post(() => TranscriptEndAnchor.BringIntoView());
        }
    }
}

file sealed class DesignTimeEntrySource : IEntrySource
{
    public Task<Result<ImmutableArray<EntryId>, ReaderError>> GetEntryIds(CancellationToken ct) =>
        Task.FromResult(Result<ImmutableArray<EntryId>, ReaderError>.Success(ImmutableArray<EntryId>.Empty));

    public Task<Result<Entry, ReaderError>> LoadEntry(EntryId id, CancellationToken ct) =>
        Task.FromResult(Result<Entry, ReaderError>.Failure(new EntryNotFound(id)));
}

file sealed class DesignTimeStartEntryStore : IGamebookStartEntryStore
{
    public Task<Result<Option<EntryId>, ReaderError>> LoadStartEntry(CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(Option<EntryId>.None()));

    public Task<Result<Option<EntryId>, ReaderError>> SaveStartEntry(Option<EntryId> startEntryId, CancellationToken ct) =>
        Task.FromResult(Result<Option<EntryId>, ReaderError>.Success(startEntryId));
}

public interface IRestartConfirmationService
{
    Task<bool> ConfirmRestartAsync(Window? owner, string message, CancellationToken ct);
}

internal sealed class RestartConfirmationService : IRestartConfirmationService
{
    public Task<bool> ConfirmRestartAsync(Window? owner, string message, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(message);

        var confirmed = false;
        var dialog = new Window
        {
            Title = "Restart reader",
            Width = 420,
            Height = 180,
            CanResize = false
        };

        var messageBlock = new TextBlock
        {
            Text = message,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        };

        var confirmButton = new Button
        {
            Content = "Restart",
            IsDefault = true,
            MinWidth = 96
        };
        confirmButton.Click += (_, _) =>
        {
            confirmed = true;
            dialog.Close(true);
        };

        var cancelButton = new Button
        {
            Content = "Cancel",
            IsCancel = true,
            MinWidth = 96
        };
        cancelButton.Click += (_, _) =>
        {
            confirmed = false;
            dialog.Close(false);
        };

        dialog.Content = new StackPanel
        {
            Margin = new Thickness(16),
            Spacing = 16,
            Children =
            {
                messageBlock,
                new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
                    Spacing = 8,
                    Children =
                    {
                        cancelButton,
                        confirmButton
                    }
                }
            }
        };

        return DialogWindowHost.ShowConfirmationAsync(dialog, owner, () => confirmed, ct);
    }
}