using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Gamebook.Domain.Ids;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Views;

public partial class CharactersView : UserControl
{
    public CharactersView()
    {
        InitializeComponent();
    }

    public event Action<EntryId>? EntryOpenRequested;

    public Func<Func<CancellationToken, Task>, Task>? OperationRunner { get; set; }

    private CharactersViewModel? ViewModel => DataContext as CharactersViewModel;

    internal WorkspaceSidebar ShareSidebarWith(Window window, Grid entriesWorkspace) =>
        new(window, entriesWorkspace, CharacterWorkspace);

    internal Task GoBackAsync() =>
        RunAsync((viewModel, ct) => viewModel.GoBackAsync(TopLevel.GetTopLevel(this) as Window, ct));

    internal Task GoForwardAsync() =>
        RunAsync((viewModel, ct) => viewModel.GoForwardAsync(TopLevel.GetTopLevel(this) as Window, ct));

    internal void FocusNewCharacterName()
    {
        if (ViewModel is { IsBusy: false })
        {
            NewNameBox.Focus();
        }
    }

    private async void BackButton_Click(object? sender, RoutedEventArgs e) => await GoBackAsync();

    private async void ForwardButton_Click(object? sender, RoutedEventArgs e) => await GoForwardAsync();

    private void NewCharacterButton_Click(object? sender, RoutedEventArgs e) => FocusNewCharacterName();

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
        await RunAsync((viewModel, ct) => viewModel.AddWithDraftProtectionAsync(viewModel.NewName, TopLevel.GetTopLevel(this) as Window, ct));

    private async void CharacterList_SelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (CharacterList.SelectedItem is not CharacterItemViewModel requested)
        {
            return;
        }

        if (ReferenceEquals(ViewModel?.Selected, requested))
        {
            return;
        }

        await RunAsync(async (viewModel, ct) =>
        {
            await viewModel.TrySelectAsync(requested, TopLevel.GetTopLevel(this) as Window, ct);
            CharacterList.SelectedItem = viewModel.Selected;
        });
    }

    private void OpenReferenceButton_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CharacterEntryReferences reference })
        {
            EntryOpenRequested?.Invoke(reference.EntryId);
        }
    }

    private async void RefreshReferencesButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAsync((viewModel, ct) => viewModel.RefreshReferencesAsync(ct));

    private async void NewNameBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            await RunAsync((viewModel, ct) => viewModel.AddWithDraftProtectionAsync(viewModel.NewName, TopLevel.GetTopLevel(this) as Window, ct));
        }
    }

    private async void RenameButton_Click(object? sender, RoutedEventArgs e) =>
        await RunAsync((viewModel, ct) =>
            viewModel.Selected is { } item ? viewModel.RenameWithDraftProtectionAsync(item, item.EditName, TopLevel.GetTopLevel(this) as Window, ct) : Task.CompletedTask);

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
