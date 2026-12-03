using System.Collections.Immutable;
using AutoFixture;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using FluentAssertions;
using Gamebook.Desktop.ViewModels;
using Gamebook.Desktop.Views;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Tests.Component;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderStartPickerTests
{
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
