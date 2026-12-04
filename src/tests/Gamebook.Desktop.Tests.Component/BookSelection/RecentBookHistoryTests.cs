using AutoFixture;
using FluentAssertions;
using Gamebook.Desktop.Tests.Component.Logging;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Component.BookSelection;

public sealed class RecentBookHistoryTests
{
    private readonly string selectedPath = Path.Combine(Path.GetTempPath(), new Fixture().Create<string>() + ".db");
    private readonly RecordingLogger<RecentBookHistory> logger = new();

    [Fact]
    public async Task Only_completed_activation_records_the_selected_path()
    {
        var recorded = new List<string>();
        var history = new RecentBookHistory(new Store(() => recorded, recorded.Add), logger);
        var promotion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var pending = history.ActivateAsync(selectedPath, (_, _) => promotion.Task, TestContext.Current.CancellationToken);
        recorded.Should().BeEmpty();
        promotion.SetResult();
        await pending;

        recorded.Should().Equal(selectedPath);
    }

    [Fact]
    public async Task Cancelled_and_failed_switches_leave_history_untouched()
    {
        var recorded = new List<string>();
        var history = new RecentBookHistory(new Store(() => recorded, recorded.Add), logger);
        var ct = TestContext.Current.CancellationToken;

        await FluentActions.Awaiting(() => history.ActivateAsync(selectedPath, (_, _) => Task.FromCanceled(new CancellationToken(true)), ct))
            .Should().ThrowAsync<OperationCanceledException>();
        await FluentActions.Awaiting(() => history.ActivateAsync(selectedPath, (_, _) => Task.FromException(new IOException()), ct))
            .Should().ThrowAsync<IOException>();

        recorded.Should().BeEmpty();
        logger.Events.Should().BeEmpty();
    }

    [Fact]
    public async Task Unavailable_preferences_allow_activation_and_warn_without_disclosing_paths()
    {
        var history = new RecentBookHistory(
            new Store(() => throw new InvalidDataException(selectedPath), path => throw new UnauthorizedAccessException(path)),
            logger);
        string? active = null;

        history.Load().Should().BeEmpty();
        await history.ActivateAsync(
            selectedPath,
            (path, _) =>
            {
                active = path;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken);

        active.Should().Be(selectedPath);
        logger.Events.Should().HaveCount(2).And.OnlyContain(e => e.Level == LogLevel.Warning && e.Exception == null);
        logger.Events.Select(e => e.EventId.Id).Should().Equal(5060, 5061);
        logger.Events.Select(e => e.Message).Should().OnlyContain(message => !message.Contains(selectedPath));
    }

    private sealed class Store(Func<IReadOnlyList<string>> load, Action<string> record) : IRecentBookStore
    {
        public IReadOnlyList<string> Load() => load();

        public void Record(string databasePath) => record(databasePath);
    }
}
