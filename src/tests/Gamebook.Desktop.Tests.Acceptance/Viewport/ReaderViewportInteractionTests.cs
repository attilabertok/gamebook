using AutoFixture;
using AutoFixture.Kernel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FluentAssertions;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.StoryPresentation;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Acceptance.Viewport;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderViewportInteractionTests
{
    private const double LayoutTolerance = 1;

    [AvaloniaFact]
    public async Task New_passages_begin_visibly_and_history_restores_each_frames_reading_offset()
    {
        var data = new GamebookFixture();
        var branch = LongEntry(data);
        var opening = LongEntry(data) with { Choices = [new Choice(data.Data.Lorem.Sentence(), branch.Id)] };
        branch = branch with { Choices = [new Choice(data.Data.Lorem.Sentence(), opening.Id)] };
        await using var scenario = await Scenario.CreateAsync(opening, branch);
        scenario.AssertCurrentPassageBeginningVisible();
        var openingOffset = scenario.ScrollIntoPassage();
        scenario.FollowChoice();
        scenario.AssertCurrentPassageBeginningVisible();
        var branchOffset = scenario.ScrollIntoPassage();
        scenario.Window.Commands.Back.Execute(null);
        scenario.DrainLayout();
        scenario.Scroll.Offset.Y.Should().BeApproximately(openingOffset.Y, LayoutTolerance);
        scenario.Window.Commands.Forward.Execute(null);
        scenario.DrainLayout();
        scenario.Scroll.Offset.Y.Should().BeApproximately(branchOffset.Y, LayoutTolerance);
        scenario.Window.Commands.Restart.Execute(null);
        scenario.DrainLayout();
        scenario.Scroll.Offset.Y.Should().BeApproximately(branchOffset.Y, LayoutTolerance);
        scenario.FollowChoice();
        scenario.Model.CurrentReadingFrame.Trail.Should().HaveCount(3);
        scenario.AssertCurrentPassageBeginningVisible();
        scenario.Scroll.IsFocused.Should().BeTrue();
    }

    [AvaloniaFact]
    public async Task Manual_reading_input_overrides_a_queued_history_restore()
    {
        var data = new GamebookFixture();
        var branch = LongEntry(data);
        var opening = LongEntry(data) with { Choices = [new Choice(data.Data.Lorem.Sentence(), branch.Id)] };
        await using var scenario = await Scenario.CreateAsync(opening, branch);
        scenario.FollowChoice();
        scenario.ScrollIntoPassage();
        scenario.Window.Commands.Back.Execute(null);
        scenario.DrainLayout();
        scenario.Window.Commands.Forward.Execute(null);
        scenario.Window.UpdateLayout();
        scenario.Window.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Home });
        scenario.Scroll.Offset = new Vector(0, scenario.Scroll.ScrollBarMaximum.Y / 3);
        var manualOffset = scenario.Scroll.Offset;
        scenario.DrainLayout();
        scenario.Scroll.Offset.Y.Should().BeApproximately(manualOffset.Y, LayoutTolerance);
    }

    [AvaloniaFact]
    public async Task Failed_navigation_preserves_the_frame_and_manual_reading_offset()
    {
        var data = new GamebookFixture();
        var missing = data.Create<Entry>();
        var opening = LongEntry(data) with { Choices = [new Choice(data.Data.Lorem.Sentence(), missing.Id)] };
        await using var scenario = await Scenario.CreateAsync(opening);
        var before = scenario.Model.CurrentReadingFrame;
        var offset = scenario.ScrollIntoPassage();
        scenario.FollowChoice();
        scenario.Model.CurrentReadingFrame.Equals(before).Should().BeTrue();
        scenario.Fixture.Errors.Should().ContainSingle();
        scenario.Scroll.Offset.Y.Should().BeApproximately(offset.Y, LayoutTolerance);
    }

    [AvaloniaFact]
    public async Task Rerendering_the_same_frame_without_a_navigation_action_does_not_jump_to_the_end()
    {
        var data = new GamebookFixture();
        var opening = LongEntry(data);
        await using var scenario = await Scenario.CreateAsync(opening);
        var before = scenario.Model.CurrentReadingFrame;
        var offset = scenario.ScrollIntoPassage();
        await scenario.Model.RestartAsync(TestContext.Current.CancellationToken);
        scenario.DrainLayout();
        scenario.Model.CurrentReadingFrame.Equals(before).Should().BeTrue();
        scenario.Scroll.Offset.Y.Should().BeApproximately(offset.Y, LayoutTolerance);
    }

    private static Entry LongEntry(GamebookFixture data) =>
        data.Create<Entry>() with { Paragraphs = [new Paragraph(data.Data.Lorem.Paragraphs(30))] };

    private sealed class Scenario(ReaderFixture fixture, MainWindow window, MainWindowViewModel model, FluentTheme theme) : IAsyncDisposable
    {
        public ReaderFixture Fixture { get; } = fixture;

        public MainWindow Window { get; } = window;

        public MainWindowViewModel Model { get; } = model;

        public ScrollViewer Scroll => Window.FindControl<ScrollViewer>("ReadingScrollViewer")!;

        public static async Task<Scenario> CreateAsync(Entry opening, params Entry[] otherEntries)
        {
            var fixture = new ReaderFixture([opening, .. otherEntries]);
            fixture.Store.SetPersistedStart(opening.Id);
            var model = fixture.Freeze<MainWindowViewModel>();
            fixture.Customize<MainWindow>(composer => composer.FromFactory(new MethodInvoker(new GreedyConstructorQuery())).OmitAutoProperties());
            var theme = new FluentTheme();
            Avalonia.Application.Current!.Styles.Add(theme);
            var window = fixture.Create<MainWindow>();
            var scenario = new Scenario(fixture, window, model, theme);
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.SizeToContent = SizeToContent.Manual;
            window.Width = 640;
            window.Height = 480;
            window.Show();
            scenario.DrainLayout();
            return scenario;
        }

        public Vector ScrollIntoPassage()
        {
            Scroll.Offset = new Vector(0, Scroll.ScrollBarMaximum.Y / 2);
            DrainLayout();
            Scroll.Offset.Y.Should().BePositive();
            return Scroll.Offset;
        }

        public void FollowChoice()
        {
            Window.GetVisualDescendants().OfType<Button>().First(button => button.Tag is Choice)
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            DrainLayout();
        }

        public void DrainLayout()
        {
            Window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Window.UpdateLayout();
        }

        public void AssertCurrentPassageBeginningVisible()
        {
            var start = ReaderStoryProjection.Build(Model.CurrentReadingFrame, CharacterPalette.Empty).CurrentPassageStartIndex
                .Match(index => index, () => throw new InvalidOperationException());
            var container = Window.FindControl<ItemsControl>("StoryItemsControl")!.ContainerFromIndex(start)!;
            container.TranslatePoint(default, Scroll)!.Value.Y.Should().BeInRange(-LayoutTolerance, Scroll.Viewport.Height);
        }

        public async ValueTask DisposeAsync()
        {
            await Fixture.Lifetime.ShutdownAsync();
            Window.Close();
            Dispatcher.UIThread.RunJobs();
            Avalonia.Application.Current!.Styles.Remove(theme);
            Fixture.Dispose();
        }
    }
}
