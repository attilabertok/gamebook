using System.Diagnostics.CodeAnalysis;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Reading;
using Gamebook.Application.StartingEntry;
using Gamebook.Infrastructure.Authoring;
using Gamebook.Infrastructure.Reading;
using Gamebook.Infrastructure.StartingEntry;
using Microsoft.EntityFrameworkCore;

namespace Gamebook.Infrastructure.Tests.Component.Persistence;

public sealed class StorageCancellationDefaultsTests
{
    [Fact]
    [SuppressMessage("Usage", "xUnit1051", Justification = "Exercises the optional token through each public calling surface.")]
    public async Task Reader_and_authoring_ports_can_query_an_empty_book_with_an_omitted_token()
    {
        using var database = new SqliteTestDatabase(nameof(Reader_and_authoring_ports_can_query_an_empty_book_with_an_omitted_token));
        await using (var context = database.CreateContext())
        {
            await context.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        var factory = database.CreateFactory();
        var entries = new EfEntrySource(factory);
        var characters = new EfCharacterSource(factory);
        var start = new EfGamebookStartEntryStore(factory);
        var authoring = new EfGamebookStore(factory);

        IEntrySource entryPort = entries;
        ICharacterSource characterPort = characters;
        IGamebookStartEntryStore startPort = start;
        IGamebookStore authoringPort = authoring;

        PersistenceTestData.UnwrapSuccess(await entries.GetEntryIds()).Should().BeEmpty();
        PersistenceTestData.UnwrapSuccess(await entryPort.GetEntryIds()).Should().BeEmpty();
        PersistenceTestData.UnwrapSuccess(await characters.LoadCharacters()).Should().BeEmpty();
        PersistenceTestData.UnwrapSuccess(await characterPort.LoadCharacters()).Should().BeEmpty();
        PersistenceTestData.UnwrapEntryIdOption(PersistenceTestData.UnwrapSuccess(await start.LoadStartEntry())).Should().BeNull();
        PersistenceTestData.UnwrapEntryIdOption(PersistenceTestData.UnwrapSuccess(await startPort.LoadStartEntry())).Should().BeNull();
        (await authoring.GetEntryIds()).Match(ids => ids, error => throw new InvalidOperationException(error.ToString())).Should().BeEmpty();
        (await authoringPort.GetEntryIds()).Match(ids => ids, error => throw new InvalidOperationException(error.ToString())).Should().BeEmpty();
    }
}
