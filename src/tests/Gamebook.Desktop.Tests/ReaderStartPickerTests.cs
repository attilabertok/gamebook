using System.Collections.Immutable;
using AutoFixture;
using AutoFixture.Kernel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.ViewModels;
using Gamebook.Desktop.Views;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using GameBook.Testing.Common;
using Gamebook.UI.Dialogs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Tests;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderStartPickerTests
{
    [AvaloniaFact]
    public async Task Cancelling_the_initial_picker_closes_the_reader_without_writing_a_start()
    {
        var data = new GamebookFixture();
        using var fixture = new ReaderFixture(data.Create<Entry>());
        fixture.Freeze<MainWindowViewModel>();
        fixture.Customize<MainWindow>(composer => composer.FromFactory(new MethodInvoker(new GreedyConstructorQuery())).OmitAutoProperties());
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.Create<MainWindow>();
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var picker = window.OwnedWindows.OfType<EntryPickerDialog>().Should().ContainSingle().Which;
            picker.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
            await fixture.Lifetime.ShutdownAsync();
            Dispatcher.UIThread.RunJobs();
            fixture.Store.SavedStarts.Should().BeEmpty();
            fixture.Source.LoadedIds.Should().BeEmpty();
            window.IsVisible.Should().BeFalse();
        }
        finally
        {
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(320, 240)]
    [InlineData(640, 480)]
    public void Long_starting_identities_leave_search_and_actions_reachable(double width, double height)
    {
        var fixture = new GamebookFixture();
        var identity = new EntryId(
            new ActId(fixture.Data.Lorem.Paragraph()),
            new ChapterId(fixture.Data.Lorem.Paragraph()),
            new SceneId(fixture.Data.Lorem.Paragraph()),
            fixture.Create<EntryCode>());
        var picker = EntryPickerViewModel.Create([identity], Option<EntryId>.Some(identity), NullLogger<EntryPickerViewModel>.Instance);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var dialog = new WindowFactory().Create<EntryPickerDialog>();
        dialog.DataContext = picker;
        try
        {
            dialog.SizeToContent = SizeToContent.Manual;
            dialog.Width = width;
            dialog.Height = height;
            dialog.Show();
            dialog.UpdateLayout();
            var start = dialog.FindControl<Button>("StartReadingButton")!;
            var search = dialog.FindControl<TextBox>("SearchBox")!;
            var startPosition = start.TranslatePoint(default, dialog)!.Value;
            (startPosition.Y + start.Bounds.Height).Should().BeLessThanOrEqualTo(dialog.ClientSize.Height);
            search.Bounds.Height.Should().BePositive();
            start.IsEnabled.Should().BeTrue();
        }
        finally
        {
            dialog.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [Fact]
    public void Search_filters_loaded_identities_case_insensitively_and_clears_a_hidden_selection()
    {
        var fixture = new GamebookFixture();
        var identities = fixture.CreateMany<EntryId>().ToImmutableArray();
        var picker = EntryPickerViewModel.Create(identities, Option<EntryId>.Some(identities.Last()), NullLogger<EntryPickerViewModel>.Instance);
        picker.SelectedEntryId.Should().Be(identities.Last());
        picker.SearchText = identities.First().Code.Value.ToUpperInvariant();
        picker.FilteredOptions.Should().ContainSingle().Which.EntryId.Should().Be(identities.First());
        picker.SelectedOption.Should().BeNull();
        picker.CanConfirm.Should().BeFalse();
        picker.SearchText = string.Empty;
        picker.FilteredOptions.Should().HaveCount(identities.Length);
        picker.SelectedOption.Should().BeNull();
        picker.CanConfirm.Should().BeFalse();
    }

    [Fact]
    public void Empty_books_and_nonmatching_queries_explain_why_start_is_unavailable()
    {
        var fixture = new GamebookFixture();
        var empty = EntryPickerViewModel.Create([], Option<EntryId>.None(), NullLogger<EntryPickerViewModel>.Instance);
        empty.HasNoMatches.Should().BeTrue();
        empty.CanConfirm.Should().BeFalse();
        empty.EmptyMessage.Should().Be("This book has no entries.");
        var picker = EntryPickerViewModel.Create([fixture.Create<EntryId>()], Option<EntryId>.None(), NullLogger<EntryPickerViewModel>.Instance);
        picker.SearchText = fixture.Create<Guid>().ToString();
        picker.HasNoMatches.Should().BeTrue();
        picker.EmptyMessage.Should().Be("No entries match your search.");
        picker.CanConfirm.Should().BeFalse();
    }

    [Fact]
    public void Missing_configured_start_falls_back_to_the_first_loaded_identity()
    {
        var fixture = new GamebookFixture();
        var identities = fixture.CreateMany<EntryId>().ToImmutableArray();
        var picker = EntryPickerViewModel.Create(identities, Option<EntryId>.Some(fixture.Create<EntryId>()), NullLogger<EntryPickerViewModel>.Instance);
        picker.SelectedEntryId.Should().Be(identities.First());
        picker.CanConfirm.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Enter_cannot_start_without_a_visible_selection_but_down_then_enter_selects_a_result()
    {
        var fixture = new GamebookFixture();
        var identities = fixture.CreateMany<EntryId>().ToImmutableArray();
        var picker = EntryPickerViewModel.Create(identities, Option<EntryId>.None(), NullLogger<EntryPickerViewModel>.Instance);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var owner = new Window();
        var dialog = new WindowFactory().Create<EntryPickerDialog>();
        dialog.DataContext = picker;
        try
        {
            owner.Show();
            var operation = new DialogHost().ShowAsync<EntryId?>(dialog, owner, TestContext.Current.CancellationToken);
            picker.SearchText = fixture.Create<Guid>().ToString();
            var search = dialog.FindControl<TextBox>("SearchBox")!;
            search.Focus();
            Press(dialog, Key.Enter, PhysicalKey.Enter);
            dialog.IsVisible.Should().BeTrue();
            picker.SearchText = string.Empty;
            Press(dialog, Key.Down, PhysicalKey.ArrowDown);
            dialog.FindControl<Button>("StartReadingButton")!.IsEnabled.Should().BeTrue();
            dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            (await operation).Should().Be(identities.First());
        }
        finally
        {
            dialog.Close();
            owner.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    private static void Press(Window window, Key key, PhysicalKey physicalKey)
    {
        window.KeyPress(key, RawInputModifiers.None, physicalKey, null);
        window.KeyRelease(key, RawInputModifiers.None, physicalKey, null);
    }
}
