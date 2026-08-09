using Avalonia.Controls;
using Avalonia.Interactivity;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly IDialogService _dialogService;

    public MainWindow()
    {
        _viewModel = null!;
        _dialogService = null!;
        InitializeComponent();
    }

    public MainWindow(MainWindowViewModel viewModel, IDialogService dialogService)
    {
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        InitializeComponent();
        DataContext = _viewModel;
        Opened += OnOpened;
    }

    private async void OnOpened(object? sender, EventArgs e)
    {
        Opened -= OnOpened;

        try
        {
            await _viewModel.RefreshAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            await _dialogService.ShowErrorAsync(exception.GetBaseException().Message, CancellationToken.None);
        }
    }

    private void NewButton_Click(object? sender, RoutedEventArgs e) =>
        _viewModel.NewEntry();

    private async void SaveButton_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            _ = await _viewModel.SaveAsync(CancellationToken.None);
        }
        catch (Exception exception)
        {
            await _dialogService.ShowErrorAsync(exception.GetBaseException().Message, CancellationToken.None);
        }
    }

    private async void EntryTree_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is not TreeView { SelectedItem: EntryTreeNodeViewModel { EntryId: { } entryId } })
        {
            return;
        }

        try
        {
            await _viewModel.SelectEntryAsync(entryId, CancellationToken.None);
        }
        catch (Exception exception)
        {
            await _dialogService.ShowErrorAsync(exception.GetBaseException().Message, CancellationToken.None);
        }
    }
}