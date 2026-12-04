using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Editor.Characters;
using Gamebook.Editor.Characters;

namespace Gamebook.Desktop.Tests.Component.Editor.Characters;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class CharactersViewTests
{
    [AvaloniaFact]
    public void Main_window_has_Entries_and_Characters_tabs()
    {
        var window = CharacterWorkspaceWindow.CreateWindow(new FakeGamebookStore());

        window.FindControl<TabControl>("WorkspaceTabs")!.Items.OfType<TabItem>().Select(tab => tab.Header)
            .Should().Equal("Entries", "Characters");
        window.GetLogicalDescendants().OfType<CharactersView>().Should().ContainSingle();
    }

    [AvaloniaFact]
    public async Task Both_workspaces_share_the_initial_auto_sized_sidebar()
    {
        using var theme = new CharacterWorkspaceTheme();
        var window = CharacterWorkspaceWindow.CreateWindow(new FakeGamebookStore());
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.Show();
            window.UpdateLayout();
            var tabs = window.FindControl<TabControl>("WorkspaceTabs")!;
            var entries = window.FindControl<TreeView>("EntryTree")!;
            var width = entries.Bounds.Width;
            width.Should().BePositive();
            tabs.SelectedIndex = 1;
            window.UpdateLayout();
            var characters = window.FindControl<CharactersView>("CharactersPage")!;
            var list = characters.FindControl<ListBox>("CharacterList")!;
            list.Bounds.Width.Should().BeApproximately(width, 1);
            var clientWidth = window.ClientSize.Width;
            window.SizeToContent = SizeToContent.Manual;
            window.Width = clientWidth / 2;
            window.UpdateLayout();
            list.Bounds.Width.Should().BeLessThan(width);
            tabs.SelectedIndex = 0;
            window.UpdateLayout();
            entries.Bounds.Width.Should().BeApproximately(list.Bounds.Width, 1);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Both_workspaces_keep_the_same_sidebar_width_when_either_splitter_moves()
    {
        using var theme = new CharacterWorkspaceTheme();
        var window = CharacterWorkspaceWindow.CreateWindow(new FakeGamebookStore());
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.SizeToContent = SizeToContent.Manual;
            window.Width = 960;
            window.Height = 640;
            window.Show();
            window.UpdateLayout();
            var tabs = window.FindControl<TabControl>("WorkspaceTabs")!;
            var entrySidebar = window.FindControl<TreeView>("EntryTree")!;
            var initial = entrySidebar.Bounds.Width;
            ResizeSidebar(window, 48);
            var adjusted = entrySidebar.Bounds.Width;
            adjusted.Should().BeGreaterThan(initial + 20);
            tabs.SelectedIndex = 1;
            window.UpdateLayout();
            var characters = window.FindControl<CharactersView>("CharactersPage")!;
            var list = characters.FindControl<ListBox>("CharacterList")!;
            list.Bounds.Width.Should().BeApproximately(adjusted, 1);
            ResizeSidebar(window, -24);
            var resized = list.Bounds.Width;
            resized.Should().BeLessThan(adjusted - 10);
            tabs.SelectedIndex = 0;
            window.UpdateLayout();
            entrySidebar.Bounds.Width.Should().BeApproximately(resized, 1);
        }
        finally
        {
            window.Close();
        }
    }

    private static void ResizeSidebar(Window window, double delta)
    {
        var splitter = window.GetVisualDescendants().OfType<GridSplitter>().Single();
        var point = splitter.TranslatePoint(new Point(splitter.Bounds.Width / 2, splitter.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseMove(point.WithX(point.X + delta));
        window.MouseUp(point.WithX(point.X + delta), MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }
}
