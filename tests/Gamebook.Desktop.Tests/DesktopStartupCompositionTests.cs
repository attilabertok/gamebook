using Gamebook.Application;
using Gamebook.Desktop;
using Gamebook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Desktop.Tests;

public sealed class DesktopStartupCompositionTests
{
    [Fact]
    public void CreateServiceProvider_registers_short_lived_reader_services_and_uses_the_data_database_path()
    {
        var baseDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "DesktopStartupCompositionTests",
            Guid.NewGuid().ToString("N"));

        try
        {
            using (var serviceProvider = DesktopComposition.CreateServiceProvider(baseDirectory))
            {
                Assert.True(Directory.Exists(Path.Combine(baseDirectory, "data")));
                Assert.NotSame(
                    serviceProvider.GetRequiredService<IDbContextFactory<GamebookDbContext>>(),
                    serviceProvider.GetRequiredService<IDbContextFactory<GamebookDbContext>>());
                Assert.NotSame(
                    serviceProvider.GetRequiredService<IEntrySource>(),
                    serviceProvider.GetRequiredService<IEntrySource>());
                Assert.NotSame(
                    serviceProvider.GetRequiredService<IGamebookStartEntryStore>(),
                    serviceProvider.GetRequiredService<IGamebookStartEntryStore>());
                Assert.NotSame(
                    serviceProvider.GetRequiredService<ReaderController>(),
                    serviceProvider.GetRequiredService<ReaderController>());

                using var context = serviceProvider
                    .GetRequiredService<IDbContextFactory<GamebookDbContext>>()
                    .CreateDbContext();

                Assert.Equal(
                    Path.Combine(baseDirectory, "data", "gamebook.db"),
                    Path.GetFullPath(context.Database.GetDbConnection().DataSource));
            }
        }
        finally
        {
            if (Directory.Exists(baseDirectory))
            {
                SqliteConnection.ClearAllPools();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Directory.Delete(baseDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public async Task InitializeDatabase_applies_migrations_and_seeds_sample_entries()
    {
        var baseDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "DesktopStartupCompositionTests",
            Guid.NewGuid().ToString("N"));

        try
        {
            using (var serviceProvider = DesktopComposition.CreateServiceProvider(baseDirectory))
            {
                DesktopComposition.InitializeDatabase(serviceProvider);

                using var context = serviceProvider
                    .GetRequiredService<IDbContextFactory<GamebookDbContext>>()
                    .CreateDbContext();
                var entrySource = serviceProvider.GetRequiredService<IEntrySource>();
                var entryIds = await entrySource.GetEntryIds(TestContext.Current.CancellationToken);
                var loadedIds = entryIds.Match(
                    onSuccess: static ids => ids,
                    onFailure: error => throw new Xunit.Sdk.XunitException(error.ToString()));

                Assert.NotEmpty(context.Database.GetAppliedMigrations());
                Assert.Equal(6, loadedIds.Length);
            }
        }
        finally
        {
            if (Directory.Exists(baseDirectory))
            {
                SqliteConnection.ClearAllPools();
                GC.Collect();
                GC.WaitForPendingFinalizers();
                Directory.Delete(baseDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public void CreateStartupResult_surfaces_service_provider_creation_failures_in_a_startup_window()
    {
        var startup = DesktopComposition.CreateStartupResult<string>(
            createServiceProvider: () => throw new InvalidOperationException("directory denied"),
            initializeDatabase: static _ => { },
            resolveMainWindow: static _ => "unused");

        Assert.Null(startup.ServiceProvider);
        Assert.Equal("directory denied", startup.FailureMessage);
    }

    [Fact]
    public void CreateStartupResult_surfaces_main_window_resolution_failures_in_a_startup_window()
    {
        using var serviceProvider = new ServiceCollection().BuildServiceProvider();

        var startup = DesktopComposition.CreateStartupResult<string>(
            createServiceProvider: () => serviceProvider,
            initializeDatabase: static _ => { },
            resolveMainWindow: static _ => throw new InvalidOperationException("main window failed"));

        Assert.Null(startup.ServiceProvider);
        Assert.Equal("main window failed", startup.FailureMessage);
    }
}
