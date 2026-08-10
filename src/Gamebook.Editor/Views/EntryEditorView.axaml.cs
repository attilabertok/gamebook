using Avalonia.Controls;
using Avalonia.Interactivity;
using Gamebook.Editor.ViewModels;

namespace Gamebook.Editor.Views;

public partial class EntryEditorView : UserControl
{
    public event EventHandler<ChoiceDraftEventArgs>? TargetPickerRequested;

    public event EventHandler<ChoiceDraftEventArgs>? OpenTargetRequested;

    public EntryEditorView()
    {
        InitializeComponent();
    }

    private void AddChoiceButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryEditorViewModel editor)
        {
            editor.AddChoice();
        }
    }

    private void RemoveChoiceButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryEditorViewModel editor
            && (sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            editor.RemoveChoice(choice);
        }
    }

    private void MoveChoiceUpButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryEditorViewModel editor
            && (sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            editor.MoveChoiceUp(choice);
        }
    }

    private void MoveChoiceDownButton_Click(object? sender, RoutedEventArgs e)
    {
        if (DataContext is EntryEditorViewModel editor
            && (sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            editor.MoveChoiceDown(choice);
        }
    }

    private void ChooseTargetButton_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            TargetPickerRequested?.Invoke(this, new ChoiceDraftEventArgs(choice));
        }
    }

    private void OpenTargetButton_Click(object? sender, RoutedEventArgs e)
    {
        if ((sender as Button)?.Tag is ChoiceDraftViewModel choice)
        {
            OpenTargetRequested?.Invoke(this, new ChoiceDraftEventArgs(choice));
        }
    }
}

public sealed class ChoiceDraftEventArgs(ChoiceDraftViewModel choice) : EventArgs
{
    public ChoiceDraftViewModel Choice { get; } =
        choice ?? throw new ArgumentNullException(nameof(choice));
}
