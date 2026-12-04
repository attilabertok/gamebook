using AutoFixture;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using FluentAssertions;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Editor.Dialogs;
using Gamebook.Testing.Common;
using Gamebook.UI.Windowing;
using EditorWindow = Gamebook.Editor.Workspace.MainWindow;
using MainWindowViewModel = Gamebook.Editor.Workspace.MainWindowViewModel;

namespace Gamebook.Desktop.Tests.Component.UI.Windowing;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class WindowSizingTests
{
    [AvaloniaFact]
    public void Reader_starts_below_the_working_area_and_leaves_native_maximize_room_for_the_whole_monitor()
    {
        var window = new Window { Content = new Border() };
        ReaderWindowLayout.Configure(window);
        try
        {
            window.Show();
            var screen = window.Screens.ScreenFromWindow(window)!;
            var workingArea = screen.WorkingArea.Size.ToSize(screen.Scaling);
            window.Width.Should().BePositive().And.BeLessThan(workingArea.Width);
            window.Height.Should().BePositive().And.BeLessThan(workingArea.Height);
            window.SizeToContent.Should().Be(SizeToContent.Manual);
            window.MaxWidth.Should().BeGreaterThanOrEqualTo(workingArea.Width);
            window.MaxHeight.Should().BeGreaterThanOrEqualTo(workingArea.Height);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Editor_fits_its_normal_content_and_allows_it_to_fill_a_maximized_or_manually_resized_window()
    {
        var fixture = new EditorFixture();
        var editor = new EditorWindow(fixture.Create<MainWindowViewModel>(), fixture.Create<IDialogService>());
        var content = (Control)editor.Content!;
        try
        {
            var screen = editor.Screens.ScreenFromWindow(editor) ?? editor.Screens.Primary!;
            var workingArea = screen.WorkingArea.Size.ToSize(screen.Scaling);
            editor.SizeToContent.Should().Be(SizeToContent.WidthAndHeight);
            editor.MaxWidth.Should().BeGreaterThanOrEqualTo(workingArea.Width);
            editor.MaxHeight.Should().BeGreaterThanOrEqualTo(workingArea.Height);
            content.MaxWidth.Should().BePositive().And.BeLessThan(workingArea.Width);
            content.MaxHeight.Should().BePositive().And.BeLessThan(workingArea.Height);

            editor.WindowState = WindowState.Maximized;
            content.MaxWidth.Should().BeGreaterThanOrEqualTo(workingArea.Width);
            content.MaxHeight.Should().BeGreaterThanOrEqualTo(workingArea.Height);

            editor.WindowState = WindowState.Normal;
            editor.SizeToContent = SizeToContent.Manual;
            content.MaxWidth.Should().BeGreaterThanOrEqualTo(workingArea.Width);
            content.MaxHeight.Should().BeGreaterThanOrEqualTo(workingArea.Height);
        }
        finally
        {
            editor.Close();
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    [InlineData(2)]
    public void Content_limits_follow_the_working_area_at_each_display_scale(double displayScale)
    {
        var fixture = new GamebookFixture();
        var workingArea = new PixelRect(default, new PixelSize(fixture.Data.Random.Int(min: 1), fixture.Data.Random.Int(min: 1)));

        var available = WindowSizing.AvailableContentSize(workingArea, displayScale);

        available.Width.Should().BePositive().And.BeLessThan(workingArea.Width / displayScale);
        available.Height.Should().BePositive().And.BeLessThan(workingArea.Height / displayScale);
    }
}
