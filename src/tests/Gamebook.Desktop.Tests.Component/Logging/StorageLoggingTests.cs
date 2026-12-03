using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.Authoring.Errors;
using Gamebook.Application.Reading;
using Gamebook.Application.StartingEntry;
using Gamebook.Domain.Entries;
using Gamebook.Domain.Errors;
using Gamebook.Domain.Foundation;
using Gamebook.Infrastructure;
using Gamebook.Infrastructure.Authoring;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Reading;
using Gamebook.Infrastructure.StartingEntry;
using Gamebook.Testing.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Gamebook.Desktop.Tests.Component.Logging;

public sealed class StorageLoggingTests
{
    [Fact]
    public async Task Registered_storage_ports_each_log_the_provider_failure_once_and_return_the_typed_error()
    {
        var fault = new SqliteException(new GamebookFixture().Data.Lorem.Sentence(), 14);
        var services = new ServiceCollection();
        services.AddSingleton<IDbContextFactory<GamebookDbContext>>(new FailingContextFactory(fault));
        var entries = RegisterLogger<EfEntrySource>(services);
        var characters = RegisterLogger<EfCharacterSource>(services);
        var start = RegisterLogger<EfGamebookStartEntryStore>(services);
        var authoring = RegisterLogger<EfGamebookStore>(services);
        services.AddReaderStorage();
        services.AddEditorStorage();
        using var provider = services.BuildServiceProvider();
        var token = TestContext.Current.CancellationToken;

        Failure(await provider.GetRequiredService<IEntrySource>().GetEntryIds(token)).Should().Be(new DatabaseFailure(fault.Message));
        Failure(await provider.GetRequiredService<ICharacterSource>().LoadCharacters(token)).Should().Be(new DatabaseFailure(fault.Message));
        Failure(await provider.GetRequiredService<IGamebookStartEntryStore>().LoadStartEntry(token)).Should().Be(new DatabaseFailure(fault.Message));
        Failure(await provider.GetRequiredService<IGamebookStore>().LoadEntries(token)).Should().Be(new EditorDatabaseFailure(fault.Message));

        AssertEvent(entries.Events.Single(), fault, 5010, nameof(IEntrySource.GetEntryIds));
        AssertEvent(start.Events.Single(), fault, 5011, nameof(IGamebookStartEntryStore.LoadStartEntry));
        AssertEvent(authoring.Events.Single(), fault, 5012, nameof(IGamebookStore.LoadEntries));
        AssertEvent(characters.Events.Single(), fault, 5013);
    }

    [Fact]
    public async Task Writes_preserve_their_provider_exception_filters()
    {
        var fixture = new GamebookFixture();
        var fault = new SqliteException(fixture.Data.Lorem.Sentence(), 14);
        var wrapped = new DbUpdateException("Update failed", new InvalidOperationException("Intermediate failure", fault));
        var factory = new FailingContextFactory(wrapped);
        var authoringLog = new RecordingLogger<EfGamebookStore>();
        var startLog = new RecordingLogger<EfGamebookStartEntryStore>();
        var authoring = new EfGamebookStore(factory, authoringLog);
        var start = new EfGamebookStartEntryStore(factory, startLog);
        var token = TestContext.Current.CancellationToken;

        (await Assert.ThrowsAsync<DbUpdateException>(() => authoring.LoadEntries(token))).Should().BeSameAs(wrapped);
        Failure(await authoring.SaveEntry(fixture.Create<Entry>(), token)).Should().Be(new EditorDatabaseFailure(fault.Message));
        AssertEvent(authoringLog.Events.Single(), fault, 5012, nameof(IGamebookStore.SaveEntry));
        (await Assert.ThrowsAsync<DbUpdateException>(() => start.SaveStartEntry(Option<EntryId>.None(), token))).Should().BeSameAs(wrapped);
        startLog.Events.Should().BeEmpty();

        var directCause = new FailingContextFactory(new DbUpdateException("Update failed", fault));
        start = new EfGamebookStartEntryStore(directCause, startLog);
        Failure(await start.SaveStartEntry(Option<EntryId>.None(), token)).Should().Be(new DatabaseFailure(fault.Message));
        AssertEvent(startLog.Events.Single(), fault, 5011, nameof(IGamebookStartEntryStore.SaveStartEntry));
    }

    [Fact]
    public async Task Unique_key_conflicts_and_cancellation_leave_the_error_log_empty()
    {
        var fixture = new GamebookFixture();
        var duplicate = new SqliteException(fixture.Data.Lorem.Sentence(), 19, 2067);
        var logger = new RecordingLogger<EfGamebookStore>();
        var store = new EfGamebookStore(new FailingContextFactory(new DbUpdateException("Update failed", duplicate)), logger);
        var entry = fixture.Create<Entry>();
        var token = TestContext.Current.CancellationToken;
        using var canceled = CancellationTokenSource.CreateLinkedTokenSource(token);
        await canceled.CancelAsync();

        Failure(await store.CreateEntryIfAbsent(entry, token)).Should().Be(new EntryAlreadyExists(entry.Id));
        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.CreateEntryIfAbsent(entry, canceled.Token));

        error.CancellationToken.Should().Be(canceled.Token);
        logger.Events.Should().BeEmpty();
    }

    private static TError Failure<T, TError>(Result<T, TError> result) =>
        result.Match(_ => throw new InvalidOperationException("Expected a storage failure."), error => error);

    private static RecordingLogger<T> RegisterLogger<T>(IServiceCollection services)
    {
        var logger = new RecordingLogger<T>();
        services.AddSingleton<ILogger<T>>(logger);
        return logger;
    }

    private static void AssertEvent(RecordedLog entry, SqliteException fault, int eventId, string? operation = null)
    {
        entry.EventId.Id.Should().Be(eventId);
        entry.Level.Should().Be(LogLevel.Error);
        entry.Exception.Should().BeSameAs(fault);
        entry.Properties["DatabaseErrorCode"].Should().Be(fault.SqliteErrorCode);
        if (operation is not null)
        {
            entry.Properties["DatabaseOperation"].Should().Be(operation);
        }

        entry.Message.Should().NotContain(fault.Message);
    }

    private sealed class FailingContextFactory(Exception fault) : IDbContextFactory<GamebookDbContext>
    {
        public GamebookDbContext CreateDbContext() => throw fault;

        public Task<GamebookDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromException<GamebookDbContext>(fault);
        }
    }
}
