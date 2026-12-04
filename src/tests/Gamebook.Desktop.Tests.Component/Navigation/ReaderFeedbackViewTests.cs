using AutoFixture;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common;

namespace Gamebook.Desktop.Tests.Component.Navigation;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderFeedbackViewTests
{
    [AvaloniaFact]
    public async Task Loading_and_recovery_are_visible_while_the_story_remains_readable()
    {
        var data = new GamebookFixture();
        var branch = data.Create<Entry>();
        var missing = data.Create<Entry>();
        var opening = data.Create<Entry>() with
        {
            Choices = [new Choice(data.Data.Lorem.Sentence(), branch.Id), new Choice(data.Data.Lorem.Sentence(), missing.Id)],
        };
        using var fixture = new ReaderFixture(opening, branch);
        fixture.Source.WithDelayedEntry(branch.Id);
        fixture.Store.SetPersistedStart(opening.Id);
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.CreateWindow();
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.Show();
            var operation = window.Actions.FollowChoiceAsync(opening.Choices.First());
            await fixture.Source.WaitForDelayedLoadToStartAsync(branch.Id, TestContext.Current.CancellationToken);
            window.UpdateLayout();
            window.FindControl<TextBlock>("ReaderWorkingText")!.IsVisible.Should().BeTrue();
            window.FindControl<ItemsControl>("CurrentChoicesControl")!.IsEnabled.Should().BeFalse();
            window.FindControl<ScrollViewer>("ReadingScrollViewer")!.IsEnabled.Should().BeTrue();
            fixture.Source.ReleaseDelayedEntry(branch.Id);
            await operation;
            await window.Actions.BackAsync();
            await window.Actions.FollowChoiceAsync(opening.Choices.Last());
            Dispatcher.UIThread.RunJobs();
            var recovery = window.FindControl<TextBlock>("ReaderRecoveryText")!;
            recovery.IsVisible.Should().BeTrue();
            recovery.Text.Should().Contain("unchanged");
            window.FindControl<TextBlock>("ReaderWorkingText")!.IsVisible.Should().BeFalse();
            window.FindControl<ItemsControl>("CurrentChoicesControl")!.IsEnabled.Should().BeTrue();
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }
}
