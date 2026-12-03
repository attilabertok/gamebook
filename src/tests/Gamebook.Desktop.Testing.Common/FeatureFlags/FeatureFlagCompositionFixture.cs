using AutoFixture;
using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.StartingEntry;
using Gamebook.Domain;
using Gamebook.Domain.Foundation;
using Gamebook.Domain.Ids;
using Gamebook.Editor;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Testing.Common;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;
using Xunit.Sdk;

namespace Gamebook.Desktop.Testing.Common.FeatureFlags;

internal sealed class FeatureFlagCompositionFixture : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("FeatureFlagComposition-");

    public string Path => directory.FullName;

    public string SelectedBookPath => System.IO.Path.Combine(Path, "selected.db");

    public static ValueTask<bool> IsExampleEnabledAsync(IServiceProvider services) =>
        services.GetRequiredService<IVariantFeatureManager>().IsEnabledAsync("EXAMPLE", TestContext.Current.CancellationToken);

    public async Task<Entry> CreateSelectedBookAsync(CancellationToken cancellationToken = default)
    {
        await using var services = EditorComposition.CreateServiceProviderForDatabase(SelectedBookPath);
        var created = await services.GetRequiredService<GamebookDatabaseCreator>().Create(SelectedBookPath, cancellationToken);
        created.Should().BeOfType<GamebookDatabaseCreationResult.Created>();

        var entry = new GamebookFixture().Create<Entry>();
        var saved = await services.GetRequiredService<IGamebookStore>().SaveEntry(entry, cancellationToken);
        saved.Match(value => value, error => throw new XunitException(error.ToString()));
        var start = await services.GetRequiredService<IGamebookStartEntryStore>().SaveStartEntry(Option<EntryId>.Some(entry.Id), cancellationToken);
        start.Match(value => value, error => throw new XunitException(error.ToString()));
        return entry;
    }

    public void Dispose()
    {
        foreach (var bookPath in new[] { System.IO.Path.Combine(Path, "data", "gamebook.db"), SelectedBookPath })
        {
            var settings = new SqliteConnectionStringBuilder { DataSource = bookPath };
            using var connection = new SqliteConnection(settings.ConnectionString);
            SqliteConnection.ClearPool(connection);
        }

        directory.Delete(recursive: true);
    }
}
