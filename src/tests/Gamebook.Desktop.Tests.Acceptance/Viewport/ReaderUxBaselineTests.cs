using AutoFixture;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Application.Reading;
using Gamebook.Desktop.BookSelection;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.StartingEntry;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Desktop.Testing.Common.Dialogs;
using Gamebook.Desktop.Testing.Common.Navigation;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Desktop.Testing.Common.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;
using Gamebook.UI.Operations;
using Gamebook.UI.Windowing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Gamebook.Desktop.Tests.Acceptance.Viewport;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderUxBaselineTests
{
    private const int ManyChoices = 20;

    public enum ReaderTheme
    {
        Light,
        Dark,
    }

    [AvaloniaTheory]
    [InlineData(960, 640, ReaderTheme.Light)]
    [InlineData(640, 480, ReaderTheme.Dark)]
    [InlineData(320, 240, ReaderTheme.Light)]
    [InlineData(320, 240, ReaderTheme.Dark)]
    public async Task Many_choices_share_the_story_scroll_surface_and_the_last_action_can_be_reached(double width, double height, ReaderTheme readerTheme)
    {
        var fixture = new GamebookFixture();
        var ending = fixture.Create<Entry>();
        var opening = new Entry(
            fixture.Create<EntryId>(),
            [new Paragraph(fixture.Data.Lorem.Paragraphs(ManyChoices))],
            [.. Enumerable.Range(0, ManyChoices).Select(_ => new Choice(fixture.Data.Lorem.Sentences(fixture.RepeatCount), ending.Id))]);
        var source = new FakeEntrySource(opening, ending);
        var store = new FakeStartEntryStore(Option<EntryId>.Some(opening.Id));
        using var lifetime = new WindowOperationLifetime();
        var model = new MainWindowViewModel(
            new ReaderController(source),
            new ReaderStartupWorkflow(source, store, NullLoggerFactory.Instance),
            new FakeCharacterSource(),
            new BusyStateCapabilityFactory(NullLoggerFactory.Instance),
            lifetime);
        var theme = new FluentTheme();
        var previousTheme = Avalonia.Application.Current!.RequestedThemeVariant;
        Avalonia.Application.Current.RequestedThemeVariant = readerTheme == ReaderTheme.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = new MainWindow(
            model,
            new FakeRestartConfirmationService(ConfirmationResult.Cancelled, []),
            new UiOperationGuard(new FakeErrorDialogService([])),
            lifetime,
            new ReaderBookSelectionFactory(new GamebookDatabaseUpgradeService()),
            NullLoggerFactory.Instance);
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.SizeToContent = SizeToContent.Manual;
            window.Width = width;
            window.Height = height;
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.Measure(new Size(window.Width, window.Height));
            window.Arrange(new Rect(0, 0, window.Width, window.Height));
            window.UpdateLayout();
            model.CurrentChoices.Should().HaveCount(ManyChoices);
            var choices = window.GetVisualDescendants().OfType<Button>().Where(button => button.Tag is Choice).ToArray();
            choices.Should().HaveCount(ManyChoices);
            var lastChoice = choices.Last();
            var scroll = lastChoice.GetVisualAncestors().OfType<ScrollViewer>().Should().ContainSingle().Which;
            window.GetVisualDescendants().OfType<StoryTextBlock>().First()
                .GetVisualAncestors().OfType<ScrollViewer>().Should().Contain(scroll);
            lastChoice.BringIntoView();
            window.UpdateLayout();
            var position = lastChoice.TranslatePoint(default, window)!.Value;
            (position.Y + lastChoice.Bounds.Height).Should().BeLessThanOrEqualTo(window.ClientSize.Height);
            position.Y.Should().BeGreaterThanOrEqualTo(0);
            store.SavedStarts.Should().ContainSingle();
            choices.First().Focus();
            foreach (var choice in choices.Skip(1))
            {
                window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
                window.FocusManager!.GetFocusedElement().Should().BeSameAs(choice);
            }

            await model.FollowChoiceAsync(opening.Choices.First(), TestContext.Current.CancellationToken);
            window.UpdateLayout();
            window.Width.Should().Be(width);
            window.Height.Should().Be(height);
        }
        finally
        {
            await lifetime.ShutdownAsync();
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Avalonia.Application.Current!.Styles.Remove(theme);
            Avalonia.Application.Current.RequestedThemeVariant = previousTheme;
        }
    }
}
