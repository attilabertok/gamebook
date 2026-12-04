using System.Diagnostics;
using System.Text.Json;
using FluentAssertions;
using Gamebook.Infrastructure.BookPreferences;
using Gamebook.Infrastructure.Testing.Common.Persistence;

namespace Gamebook.Infrastructure.Tests.Component.BookPreferences;

public sealed class DatabaseSelectionPreferenceStoreTests : IDisposable
{
    private readonly string preferenceDirectory;
    private readonly string preferencePath;

    public DatabaseSelectionPreferenceStoreTests()
    {
        preferenceDirectory = Path.Combine(
            AppContext.BaseDirectory,
            nameof(DatabaseSelectionPreferenceStoreTests),
            Guid.NewGuid().ToString("N"));
        preferencePath = Path.Combine(preferenceDirectory, "database-selection.v1.json");
    }

    [Fact]
    public void Load_when_preference_is_missing_returns_no_selection()
    {
        var store = CreateStore();

        var selection = store.Load();

        selection.Should().BeNull();
    }

    [Fact]
    public void Save_then_load_persists_an_absolute_database_path()
    {
        var expected = Path.Combine(preferenceDirectory, "story.db");
        var store = CreateStore();

        store.Save(expected);

        store.Load().Should().Be(expected);
        using var document = JsonDocument.Parse(File.ReadAllText(preferencePath));
        document.RootElement.GetProperty("version").GetInt32().Should().Be(1);
        document.RootElement.GetProperty("databasePath").GetString().Should().Be(expected);
        document.RootElement.EnumerateObject().Count().Should().Be(2);
    }

    [Fact]
    public void Save_accepts_an_absolute_path_with_an_uppercase_db_extension()
    {
        var expected = Path.Combine(preferenceDirectory, "story.DB");
        var store = CreateStore();

        store.Save(expected);

        store.Load().Should().Be(expected);
    }

    [Fact]
    public void Save_replaces_an_existing_physical_preference()
    {
        var store = CreateStore();
        var first = Path.Combine(preferenceDirectory, "first.db");
        var second = Path.Combine(preferenceDirectory, "second.db");

        store.Save(first);
        store.Save(second);

        store.Load().Should().Be(second);
        Directory.GetFiles(preferenceDirectory, "*.tmp").Should().BeEmpty();
    }

    [Fact]
    public void Load_when_preference_is_corrupt_deletes_it_and_returns_no_selection()
    {
        Directory.CreateDirectory(preferenceDirectory);
        File.WriteAllText(preferencePath, "{not json");
        var store = CreateStore();

        var selection = store.Load();

        selection.Should().BeNull();
        File.Exists(preferencePath).Should().BeFalse();
    }

    [Theory]
    [InlineData("story")]
    [InlineData("story.sqlite")]
    [InlineData("story.dbx")]
    public void Load_when_preference_contains_an_unsupported_absolute_database_path_deletes_it_and_returns_no_selection(
        string fileName)
    {
        var persistedPath = Path.Combine(preferenceDirectory, fileName);
        Directory.CreateDirectory(preferenceDirectory);
        File.WriteAllText(
            preferencePath,
            JsonSerializer.Serialize(new { version = 1, databasePath = persistedPath }));
        var store = CreateStore();

        var selection = store.Load();

        selection.Should().BeNull();
        File.Exists(preferencePath).Should().BeFalse();
    }

    [Fact]
    public void Per_user_mutex_releases_exclusive_access_when_the_action_fails()
    {
        var exclusiveAccess = CreateProductionMutex();

        FluentActions.Invoking(() => exclusiveAccess.Execute(() => throw new InvalidOperationException("expected"))).Should().ThrowExactly<InvalidOperationException>();

        var executed = false;
        exclusiveAccess.Execute(() => executed = true);

        executed.Should().BeTrue();
    }

    [Fact]
    public void Per_user_mutex_grants_its_owner_access_to_an_existing_mutex()
    {
        var firstMutex = CreateProductionMutex();
        var secondMutex = CreateProductionMutex();
        var secondActionExecuted = false;

        firstMutex.Execute(
            () => secondMutex.Execute(() => secondActionExecuted = true));

        secondActionExecuted.Should().BeTrue();
    }

    [Fact]
    public async Task Should_TimeOutThenReacquireAccess_When_AnotherInstanceHoldsTheWindowsMutex()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var firstMutex = CreateProductionMutex();
        var secondMutex = CreateProductionMutex();
        var cancellationToken = TestContext.Current.CancellationToken;
        var upperBound = TimeSpan.FromSeconds(2);
        var firstActionStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var contentionStarted = new ManualResetEventSlim();
        using var releaseFirstAction = new ManualResetEventSlim();
        var firstExecution = Task.Factory.StartNew(
            () => firstMutex.Execute(
                () =>
                {
                    firstActionStarted.SetResult();
                    contentionStarted.Wait(cancellationToken);
                    releaseFirstAction.Wait(upperBound, cancellationToken);
                }),
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);

        try
        {
            // Propagate an owner startup failure as well as a successful acquisition.
            await Task.WhenAny(firstActionStarted.Task, firstExecution).Unwrap().WaitAsync(cancellationToken);

            var secondActionExecuted = false;
            var elapsed = Stopwatch.StartNew();
            contentionStarted.Set();
            var failure = Record.Exception(() => secondMutex.Execute(() => secondActionExecuted = true));
            elapsed.Stop();

            releaseFirstAction.Set();
            failure.Should().BeOfType<TimeoutException>();
            elapsed.Elapsed.Should().BeLessThan(upperBound);
            secondActionExecuted.Should().BeFalse();

            await firstExecution;
            secondMutex.Execute(() => secondActionExecuted = true);

            secondActionExecuted.Should().BeTrue();
        }
        finally
        {
            contentionStarted.Set();
            releaseFirstAction.Set();
            await firstExecution;
        }
    }

    [Fact]
    public void Save_on_windows_when_physical_replace_target_is_locked_retains_preference_and_cleans_staging()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        var store = CreateStore();
        var existing = Path.Combine(preferenceDirectory, "existing.db");
        var replacement = Path.Combine(preferenceDirectory, "replacement.db");
        store.Save(existing);

        using (File.Open(preferencePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            FluentActions.Invoking(() => store.Save(replacement)).Should().ThrowExactly<IOException>();
        }

        store.Load().Should().Be(existing);
        Directory.GetFiles(preferenceDirectory, "*.tmp").Should().BeEmpty();
    }

    public void Dispose()
    {
        if (Directory.Exists(preferenceDirectory))
        {
            Directory.Delete(preferenceDirectory, recursive: true);
        }
    }

    private IDatabaseSelectionPreferenceStoreExclusiveAccess CreateProductionMutex()
        => new DatabaseSelectionPreferenceStore.PerUserNamedMutex(Path.GetFileName(preferenceDirectory));

    private DatabaseSelectionPreferenceStore CreateStore() =>
        new(
            new FixedPreferencePath(preferencePath),
            new TrackingExclusiveAccess(),
            new PhysicalPreferenceFileSystem());
}
