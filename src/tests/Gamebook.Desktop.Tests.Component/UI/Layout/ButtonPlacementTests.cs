using AutoFixture;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Editor;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Characters;
using Gamebook.Domain.Entries;
using Gamebook.Editor.Characters;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Playtesting;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;
using Gamebook.UI.Story;

namespace Gamebook.Desktop.Tests.Component.UI.Layout;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ButtonPlacementTests
{
    [AvaloniaTheory]
    [InlineData(320, 240)]
    [InlineData(640, 480)]
    [InlineData(960, 640)]
    public async Task Reader_toolbar_groups_history_and_keeps_restart_reachable(int width, int height)
    {
        var entry = new GamebookFixture().Create<Entry>();
        using var fixture = new ReaderFixture(entry);
        fixture.Store.SetPersistedStart(entry.Id);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.CreateWindow();
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.Show();
            Resize(window, width, height);
            var navigation = window.FindControl<WrapPanel>("ReaderNavigationCommands");
            navigation.Should().NotBeNull();
            navigation!.GetLogicalDescendants().OfType<Button>().Select(AutomationProperties.GetName)
                .Should().Equal("Back", "Forward");
            var restart = window.FindControl<Button>("RestartStoryButton")!;
            navigation.GetLogicalDescendants().Should().NotContain(restart);
            foreach (var action in window.FindControl<WrapPanel>("ReaderToolbar")!.GetLogicalDescendants().OfType<Button>())
            {
                AssertReachable(action, window);
            }
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaTheory]
    [InlineData(320, 240)]
    [InlineData(640, 480)]
    [InlineData(960, 640)]
    public async Task Playtest_uses_navigation_header_and_edit_close_footer(int width, int height)
    {
        var fixture = new EditorFixture();
        fixture.Inject(new ActId(fixture.Data.Lorem.Paragraphs(fixture.RepeatCount)));
        var entry = fixture.Create<Entry>();
        fixture.Inject<IEnumerable<Entry>>([entry]);
        fixture.Inject(CharacterPalette.Empty);
        var model = fixture.Create<PlaytestViewModel>();
        await model.StartAsync(entry.Id, TestContext.Current.CancellationToken);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var owner = new Window();
        owner.Show();
        var dialog = new WindowFactory().Create<PlaytestDialog>();
        var operation = dialog.ShowNavigationAsync(owner, model, TestContext.Current.CancellationToken);
        try
        {
            Resize(dialog, width, height);
            var footer = dialog.GetLogicalDescendants().OfType<WrapPanel>().SingleOrDefault(panel => panel.Name == "PlaytestFooter");
            footer.Should().NotBeNull();
            footer!.Children.OfType<Button>().Select(button => button.Content).Should().Equal("Edit this entry", "Close");
            foreach (var action in footer.Children.OfType<Button>())
            {
                AssertReachable(action, dialog);
            }

            footer.Children.OfType<Button>().First().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            (await operation).Match(intent => intent.Should().BeOfType<EditorNavigationIntentBase.EditEntry>().Which.Target, () => throw new InvalidOperationException())
                .Should().Be(entry.Id);
        }
        finally
        {
            dialog.Close();
            owner.Close();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [AvaloniaFact]
    public async Task Character_deletion_has_a_separate_character_level_section()
    {
        var fixture = new EditorFixture();
        fixture.Store.Characters.Add(fixture.Create<Character>());
        var model = fixture.Create<CharactersViewModel>();
        await model.RefreshAsync(TestContext.Current.CancellationToken);
        model.Selected = model.Items.Single();
        var view = new CharactersView { DataContext = model };

        var actions = view.FindControl<Border>("CharacterActionsSection");
        actions.Should().NotBeNull();
        actions!.GetLogicalDescendants().Should().Contain(view.FindControl<Button>("DeleteButton")!);
        actions.GetLogicalDescendants().Should().NotContain(view.FindControl<Button>("ApplyButton")!);
        actions.GetLogicalDescendants().Should().NotContain(view.FindControl<Button>("RevertButton")!);
    }

    internal static void Resize(Window window, int width, int height)
    {
        window.SizeToContent = SizeToContent.Manual;
        window.MinWidth = width;
        window.MinHeight = height;
        window.MaxWidth = width;
        window.MaxHeight = height;
        window.Width = width;
        window.Height = height;
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        window.ClientSize.Width.Should().Be(width);
        window.ClientSize.Height.Should().Be(height);
    }

    internal static void AssertReachable(Control action, Window window)
    {
        action.IsEffectivelyVisible.Should().BeTrue();
        action.Bounds.Width.Should().BePositive();
        var position = action.TranslatePoint(default, window)!.Value;
        position.X.Should().BeGreaterThanOrEqualTo(0);
        position.Y.Should().BeGreaterThanOrEqualTo(0);
        (position.X + action.Bounds.Width).Should().BeLessThanOrEqualTo(window.ClientSize.Width);
        (position.Y + action.Bounds.Height).Should().BeLessThanOrEqualTo(window.ClientSize.Height);
    }
}
