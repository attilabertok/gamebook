using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Views;

public partial class CharactersView : UserControl
{
    public CharactersView()
    {
        InitializeComponent();
    }

    public Func<Func<CancellationToken, Task>, Task>? OperationRunner { get; set; }

    private CharactersViewModel? ViewModel => DataContext as CharactersViewModel;

    private Task RunAsync(Func<CharactersViewModel, CancellationToken, Task> operation)
    {
        if (ViewModel is not { } viewModel)
        {
            return Task.CompletedTask;
        }

        Task Run(CancellationToken ct) => operation(viewModel, ct);

        return OperationRunner is { } runner ? runner(Run) : Run(CancellationToken.None);
    }

    private async void AddButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAsync((viewModel, ct) => viewModel.AddAsync(viewModel.NewName, ct));

    private async void NewNameBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await RunAsync((viewModel, ct) => viewModel.AddAsync(viewModel.NewName, ct));
        }
    }

    private async void RenameButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAsync((viewModel, ct) =>
            viewModel.Selected is { } item ? viewModel.RenameAsync(item, item.EditName, ct) : Task.CompletedTask);

    private async void ApplyButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAsync((viewModel, ct) =>
            viewModel.Selected is { } item ? viewModel.ApplyColorAsync(item, ct) : Task.CompletedTask);

    private void RevertButton_Click(object? sender, RoutedEventArgs e) => ViewModel?.Selected?.Revert();

    private async void HexBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await RunAsync((viewModel, ct) =>
                viewModel.Selected is { } item ? viewModel.ApplyColorAsync(item, ct) : Task.CompletedTask);
        }
    }

    private async void DeleteButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAsync((viewModel, ct) =>
            viewModel.Selected is { } item ? viewModel.DeleteAsync(item, ct) : Task.CompletedTask);
}
