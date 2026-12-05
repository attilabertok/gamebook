using FluentAssertions;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Application.StartingEntry;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Startup;
using Gamebook.Editor.Workspace;
using Gamebook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Sdk;

namespace Gamebook.Desktop.Tests.Component.Editor.Startup;

public sealed class EditorStartupCompositionTests
{
    [Fact]
    public async Task CreateServiceProvider_registers_editor_services_and_uses_the_executable_data_database_path()
    {
        var baseDirectory = CreateBaseDirectory();

        try
        {
            await using var serviceProvider = await EditorComposition.CreateServiceProviderAsync(baseDirectory);

            Directory.Exists(Path.Combine(baseDirectory, "data")).Should().BeTrue();
            serviceProvider.GetRequiredService<IDbContextFactory<GamebookDbContext>>().Should().NotBeSameAs(serviceProvider.GetRequiredService<IDbContextFactory<GamebookDbContext>>());
            serviceProvider.GetRequiredService<IGamebookStore>().Should().NotBeSameAs(serviceProvider.GetRequiredService<IGamebookStore>());
            serviceProvider.GetRequiredService<IGamebookStartEntryStore>().Should().NotBeSameAs(serviceProvider.GetRequiredService<IGamebookStartEntryStore>());
            serviceProvider.GetRequiredService<EditorAuthoringService>().Should().NotBeSameAs(serviceProvider.GetRequiredService<EditorAuthoringService>());
            serviceProvider.GetRequiredService<IEntryWriter>().Should().BeOfType<LoggingEntryWriter>();
            serviceProvider.GetRequiredService<EntryEditorViewModel>().Should().NotBeNull();
            serviceProvider.GetRequiredService<MainWindowViewModel>().Should().NotBeNull();
            serviceProvider.GetRequiredService<EditorNavigationService>().Should().NotBeNull();
            serviceProvider.GetRequiredService<IDialogService>().Should().NotBeNull();

            using var context = serviceProvider
                .GetRequiredService<IDbContextFactory<GamebookDbContext>>()
                .CreateDbContext();

            Path.GetFullPath(context.Database.GetDbConnection().DataSource).Should().Be(Path.Combine(baseDirectory, "data", "gamebook.db"));
        }
        finally
        {
            DeleteBaseDirectory(baseDirectory);
        }
    }

    [Fact]
    public async Task InitializeDatabase_applies_migrations_and_seeds_sample_entries()
    {
        var baseDirectory = CreateBaseDirectory();

        try
        {
            await using var serviceProvider = await EditorComposition.CreateServiceProviderAsync(baseDirectory);
            EditorComposition.InitializeDatabase(serviceProvider);

            using var context = serviceProvider
                .GetRequiredService<IDbContextFactory<GamebookDbContext>>()
                .CreateDbContext();
            var entries = await serviceProvider
                .GetRequiredService<IGamebookStore>()
                .LoadEntries(TestContext.Current.CancellationToken);

            var loadedEntries = entries.Match(
                onSuccess: static result => result,
                onFailure: error => throw new XunitException(error.ToString()));

            context.Database.GetAppliedMigrations().Should().NotBeEmpty();
            loadedEntries.Length.Should().Be(6);
        }
        finally
        {
            DeleteBaseDirectory(baseDirectory);
        }
    }

    [Fact]
    public async Task CreateStartupResult_surfaces_initialization_errors()
    {
        DisposableService? disposable = null;
        var serviceProvider = new ServiceCollection()
            .AddSingleton<DisposableService>()
            .BuildServiceProvider();

        var startup = await EditorComposition.CreateStartupResultAsync<string>(
            createServiceProvider: () => serviceProvider,
            initializeDatabase: provider =>
            {
                disposable = provider.GetRequiredService<DisposableService>();
                throw new InvalidOperationException("migration failed");
            },
            resolveMainWindow: static _ => "unused");

        startup.Should().BeOfType<EditorStartupResultBase<string>.Failed>().Which.Message.Should().Be("migration failed");
        disposable!.IsDisposed.Should().BeTrue();
    }

    [Fact]
    public async Task CreateStartupResult_async_disposes_async_only_services_without_masking_the_startup_error()
    {
        AsyncOnlyDisposableService? disposable = null;
        var serviceProvider = new ServiceCollection()
            .AddSingleton<AsyncOnlyDisposableService>()
            .BuildServiceProvider();

        var startup = await EditorComposition.CreateStartupResultAsync<string>(
            createServiceProvider: () => serviceProvider,
            initializeDatabase: provider =>
            {
                disposable = provider.GetRequiredService<AsyncOnlyDisposableService>();
                throw new InvalidOperationException("migration failed");
            },
            resolveMainWindow: static _ => "unused");

        startup.Should().BeOfType<EditorStartupResultBase<string>.Failed>().Which.Message.Should().Be("migration failed");
        disposable!.IsAsyncDisposed.Should().BeTrue();
    }

    private static string CreateBaseDirectory() =>
        Path.Combine(
            AppContext.BaseDirectory,
            nameof(EditorStartupCompositionTests),
            Guid.NewGuid().ToString("N"));

    private static void DeleteBaseDirectory(string baseDirectory)
    {
        if (!Directory.Exists(baseDirectory))
        {
            return;
        }

        SqliteConnection.ClearAllPools();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Directory.Delete(baseDirectory, recursive: true);
    }

    private sealed class DisposableService : IDisposable
    {
        public bool IsDisposed { get; private set; }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class AsyncOnlyDisposableService : IAsyncDisposable
    {
        public bool IsAsyncDisposed { get; private set; }

        public ValueTask DisposeAsync()
        {
            IsAsyncDisposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
