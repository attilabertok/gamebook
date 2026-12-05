using FluentAssertions;
using Gamebook.Application.Reading;
using Gamebook.Application.StartingEntry;
using Gamebook.Desktop.Startup;
using Gamebook.Infrastructure.Persistence;
using Gamebook.Infrastructure.Reading;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Desktop.Tests.Component.Startup;

public sealed class DesktopStartupCompositionTests
{
    [Fact]
    public async Task CreateServiceProvider_registers_short_lived_reader_services_and_uses_the_data_database_path()
    {
        var baseDirectory = Path.Combine(
            AppContext.BaseDirectory,
            "DesktopStartupCompositionTests",
            Guid.NewGuid().ToString("N"));

        try
        {
            await using (var serviceProvider = await DesktopComposition.CreateServiceProviderAsync(baseDirectory))
            {
                Directory.Exists(Path.Combine(baseDirectory, "data")).Should().BeTrue();
                serviceProvider.GetRequiredService<IDbContextFactory<GamebookDbContext>>().Should().NotBeSameAs(serviceProvider.GetRequiredService<IDbContextFactory<GamebookDbContext>>());
                serviceProvider.GetRequiredService<IEntrySource>().Should().NotBeSameAs(serviceProvider.GetRequiredService<IEntrySource>());
                serviceProvider.GetRequiredService<ICharacterSource>().Should().BeOfType<EfCharacterSource>();
                serviceProvider.GetRequiredService<IGamebookStartEntryStore>().Should().NotBeSameAs(serviceProvider.GetRequiredService<IGamebookStartEntryStore>());
                serviceProvider.GetRequiredService<ReaderController>().Should().NotBeSameAs(serviceProvider.GetRequiredService<ReaderController>());

                using var context = serviceProvider
                    .GetRequiredService<IDbContextFactory<GamebookDbContext>>()
                    .CreateDbContext();

                Path.GetFullPath(context.Database.GetDbConnection().DataSource).Should().Be(Path.Combine(baseDirectory, "data", "gamebook.db"));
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
            await using (var serviceProvider = await DesktopComposition.CreateServiceProviderAsync(baseDirectory))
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

                context.Database.GetAppliedMigrations().Should().NotBeEmpty();
                loadedIds.Length.Should().Be(6);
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
    public async Task CreateStartupResult_surfaces_service_provider_creation_failures_in_a_startup_window()
    {
        var startup = await DesktopComposition.CreateStartupResultAsync<string>(
            createServiceProvider: () => throw new InvalidOperationException("directory denied"),
            initializeDatabase: static _ => { },
            resolveMainWindow: static _ => "unused");

        startup.Should().BeOfType<DesktopStartupResultBase<string>.Failed>().Which.Message.Should().Be("directory denied");
    }

    [Fact]
    public async Task CreateStartupResult_surfaces_main_window_resolution_failures_in_a_startup_window()
    {
        using var serviceProvider = new ServiceCollection().BuildServiceProvider();

        var startup = await DesktopComposition.CreateStartupResultAsync<string>(
            createServiceProvider: () => serviceProvider,
            initializeDatabase: static _ => { },
            resolveMainWindow: static _ => throw new InvalidOperationException("main window failed"));

        startup.Should().BeOfType<DesktopStartupResultBase<string>.Failed>().Which.Message.Should().Be("main window failed");
    }
}
