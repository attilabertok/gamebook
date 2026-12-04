using AutoFixture;
using AutoFixture.Kernel;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using FluentAssertions;
using Gamebook.Desktop.BookSelection;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.Testing.Common.Navigation;
using Gamebook.Desktop.Testing.Common.Reading;
using Gamebook.Domain.Entries;
using Gamebook.Testing.Common;
using Gamebook.UI.Dialogs;
using Gamebook.UI.Operations;

namespace Gamebook.Desktop.Tests.Component.Reading;

[Collection(nameof(AvaloniaTestCollection))]
public sealed class ReaderSessionTests
{
    [AvaloniaFact]
    public async Task Opening_the_active_window_path_preserves_the_session_without_replacement()
    {
        using var fixture = new ReaderFixture();
        var session = new ReaderSessionContext(Path.Combine(Path.GetTempPath(), fixture.Data.System.FileName("db")));
        fixture.Inject(session);
        var window = fixture.CreateWindow();
        var replacements = new List<string>();
        window.SetDatabaseSwitcher((path, _) =>
        {
            replacements.Add(path);
            return Task.CompletedTask;
        });
        try
        {
            (await window.Actions.OpenBookAsync(session.DatabasePath)).Should().Be(UiOperationOutcome.Cancelled);
            replacements.Should().BeEmpty();
            window.Session.Should().BeSameAs(session);
            fixture.Lifetime.IsShutdownRequested.Should().BeFalse();
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
        }
    }

    [AvaloniaTheory]
    [InlineData(ConfirmationResult.Cancelled, UiOperationOutcome.Cancelled, 1)]
    [InlineData(ConfirmationResult.Confirmed, UiOperationOutcome.Completed, 2)]
    public async Task Restart_reloads_the_opening_only_after_confirmation(
        ConfirmationResult decision, UiOperationOutcome expectedOutcome, int expectedLoads)
    {
        var opening = new GamebookFixture().Create<Entry>();
        using var fixture = new ReaderFixture(opening);
        var events = new List<string>();
        fixture.Inject<IRestartConfirmationService>(new FakeRestartConfirmationService(decision, events));
        var window = fixture.CreateWindow();
        try
        {
            await window.Actions.StartAsync(opening.Id);
            (await window.Actions.RestartAsync()).Should().Be(expectedOutcome);
            events.Should().Equal("confirm");
            fixture.Source.LoadedIds.Should().Equal(Enumerable.Repeat(opening.Id, expectedLoads));
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task Window_shows_book_identity_and_routes_restart_shortcuts_without_reinitializing_a_prepared_book()
    {
        var data = new GamebookFixture();
        var entry = data.Create<Entry>();
        using var fixture = new ReaderFixture(entry);
        fixture.Store.SetPersistedStart(entry.Id);
        fixture.Freeze<MainWindowViewModel>();
        var context = new ReaderSessionContext(Path.Combine(Path.GetTempPath(), data.Data.System.FileName("db")));
        fixture.Inject(context);
        fixture.Customize<MainWindow>(composer => composer.FromFactory(new MethodInvoker(new GreedyConstructorQuery())).OmitAutoProperties());
        var theme = new FluentTheme();
        Avalonia.Application.Current!.Styles.Add(theme);
        var window = fixture.Create<MainWindow>();
        try
        {
            await window.PrepareForDatabaseReplacementAsync(TestContext.Current.CancellationToken);
            window.Show();
            window.UpdateLayout();
            window.Title.Should().Be(context.WindowTitle);
            window.FindControl<SelectableTextBlock>("BookPathText")!.Text.Should().Be(context.DatabasePath);
            fixture.Store.SavedStarts.Should().ContainSingle();
            window.KeyPress(Key.Home, RawInputModifiers.None, PhysicalKey.None, null);
            window.KeyRelease(Key.Home, RawInputModifiers.None, PhysicalKey.None, null);
            fixture.RestartEvents.Should().BeEmpty();
            window.KeyPress(Key.R, RawInputModifiers.Control, PhysicalKey.None, null);
            window.KeyRelease(Key.R, RawInputModifiers.Control, PhysicalKey.None, null);
            fixture.RestartEvents.Should().ContainSingle();
            fixture.Store.SavedStarts.Should().ContainSingle();
        }
        finally
        {
            await fixture.Lifetime.ShutdownAsync();
            window.Close();
            Dispatcher.UIThread.RunJobs();
            Avalonia.Application.Current!.Styles.Remove(theme);
        }
    }

    [Fact]
    public void Session_identity_uses_the_actual_book_path_and_filename()
    {
        var fixture = new GamebookFixture();
        var bookPaths = fixture.CreateMany<Guid>(2).Select(id => Path.Combine(Path.GetTempPath(), id.ToString(), fixture.Data.System.FileName("db"))).ToArray();
        var sessions = bookPaths.Select(path => new ReaderSessionContext(path)).ToArray();
        foreach (var (session, path) in sessions.Zip(bookPaths))
        {
            session.DatabasePath.Should().Be(Path.GetFullPath(path));
            session.BookDisplayName.Should().Be(Path.GetFileName(path));
            session.WindowTitle.Should().Be($"{Path.GetFileName(path)} — Gamebook Reader");
        }

        sessions[0].Should().NotBe(sessions[1]);
    }

    [Theory]
    [InlineData(Key.O, KeyModifiers.Control, ReaderActionKind.OpenBook)]
    [InlineData(Key.R, KeyModifiers.Control, ReaderActionKind.Restart)]
    [InlineData(Key.Left, KeyModifiers.Alt, ReaderActionKind.Back)]
    [InlineData(Key.Right, KeyModifiers.Alt, ReaderActionKind.Forward)]
    public void Shortcuts_name_their_reader_action(Key key, KeyModifiers modifiers, ReaderActionKind expected) =>
        ReaderShortcutPolicy.Resolve(key, modifiers).Match(action => action, () => throw new InvalidOperationException()).Should().Be(expected);

    [Theory]
    [InlineData(Key.Home, KeyModifiers.None)]
    [InlineData(Key.Home, KeyModifiers.Control)]
    [InlineData(Key.O, KeyModifiers.Control | KeyModifiers.Shift)]
    [InlineData(Key.R, KeyModifiers.Control | KeyModifiers.Alt)]
    public void Ordinary_scrolling_and_other_modified_keys_are_not_reader_commands(Key key, KeyModifiers modifiers) =>
        ReaderShortcutPolicy.Resolve(key, modifiers).Match(_ => false, () => true).Should().BeTrue();
}
