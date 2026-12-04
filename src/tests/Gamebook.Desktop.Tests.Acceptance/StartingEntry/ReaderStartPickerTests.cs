using AutoFixture;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.StartingEntry;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Acceptance.StartingEntry;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderStartPickerTests
{
    public enum Dismissal
    {
        CancelButton,
        Escape,
        WindowClose,
    }

    [AvaloniaTheory]
    [InlineData(Dismissal.CancelButton)]
    [InlineData(Dismissal.Escape)]
    [InlineData(Dismissal.WindowClose)]
    public async Task Cancelling_the_initial_picker_leaves_an_empty_reader_that_can_open_a_book_or_start_again(Dismissal dismissal)
    {
        var data = new GamebookFixture();
        var opening = data.Create<Entry>();
        using var fixture = new ReaderFixture(opening);
        fixture.Store.SetPersistedStart(opening.Id);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.CreateWindow();
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var picker = window.OwnedWindows.OfType<EntryPickerDialog>().Should().ContainSingle().Which;
            switch (dismissal)
            {
                case Dismissal.CancelButton:
                    Click(picker, picker.GetLogicalDescendants().OfType<Button>().Single(button => button.IsCancel));
                    break;
                case Dismissal.Escape:
                    picker.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                    break;
                case Dismissal.WindowClose:
                    picker.Close();
                    break;
            }

            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            picker.IsVisible.Should().BeFalse();
            window.IsVisible.Should().BeTrue();
            fixture.Lifetime.IsShutdownRequested.Should().BeFalse();
            window.FindControl<ItemsControl>("StoryItemsControl")!.Items.Should().BeEmpty();
            window.FindControl<ItemsControl>("CurrentChoicesControl")!.Items.Should().BeEmpty();
            window.FindControl<TextBlock>("EndingText")!.IsVisible.Should().BeFalse();
            fixture.Store.CurrentPersistedStart.Should().Be(opening.Id);
            fixture.Store.SavedStarts.Should().BeEmpty();
            fixture.Source.LoadedIds.Should().BeEmpty();

            var file = window.GetLogicalDescendants().OfType<Menu>().Single().Items.OfType<MenuItem>().Single();
            file.Open();
            file.Items.OfType<MenuItem>().Single(item => item.Command == window.Commands.OpenBook).IsEffectivelyEnabled.Should().BeTrue();
            window.FindControl<MenuItem>("RecentBooksMenu")!.IsEffectivelyEnabled.Should().BeTrue();
            file.Close();
            var actions = new List<ReaderActionKind>();
            window.Actions.NavigationStarted += action => actions.Add(action.Kind);
            window.KeyPress(Key.O, RawInputModifiers.Control, PhysicalKey.O, null);
            window.KeyRelease(Key.O, RawInputModifiers.Control, PhysicalKey.O, null);
            actions.Should().ContainSingle(kind => kind == ReaderActionKind.OpenBook);

            var chooseStart = window.FindControl<Button>("ChooseStartingEntryButton")!;
            chooseStart.IsEffectivelyVisible.Should().BeTrue();
            Click(window, chooseStart);
            var secondPicker = window.OwnedWindows.OfType<EntryPickerDialog>().Should().ContainSingle().Which;
            window.Commands.OpenBook.CanExecute(null).Should().BeFalse();
            chooseStart.IsEnabled.Should().BeFalse();
            Click(secondPicker, secondPicker.FindControl<Button>("StartReadingButton")!);
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            fixture.Store.SavedStarts.Should().Equal(opening.Id);
            fixture.Source.LoadedIds.Should().Equal(opening.Id);
            window.FindControl<ItemsControl>("StoryItemsControl")!.Items.Should().NotBeEmpty();
            chooseStart.IsEffectivelyVisible.Should().BeFalse();
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    private static void Click(Window window, Button button)
    {
        window.UpdateLayout();
        var centre = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
        window.MouseMove(centre);
        window.MouseDown(centre, MouseButton.Left);
        window.MouseUp(centre, MouseButton.Left);
    }
}
