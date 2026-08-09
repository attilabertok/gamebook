using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Editor;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Sdk;

namespace Gamebook.Desktop.Tests.Editor;

public sealed class EditorStartupCompositionTests
{
    [Fact]
    public void CreateServiceProvider_registers_editor_services_and_uses_the_executable_data_database_path()
    {
        var baseDirectory = CreateBaseDirectory();

        try
        {
            using var serviceProvider = EditorComposition.CreateServiceProvider(baseDirectory);

            Assert.True(Directory.Exists(Path.Combine(baseDirectory, "data")));
            Assert.NotSame(
                serviceProvider.GetRequiredService<IDbContextFactory<GamebookDbContext>>(),
                serviceProvider.GetRequiredService<IDbContextFactory<GamebookDbContext>>());
            Assert.NotSame(
                serviceProvider.GetRequiredService<IGamebookStore>(),
                serviceProvider.GetRequiredService<IGamebookStore>());
            Assert.NotSame(
                serviceProvider.GetRequiredService<IGamebookStartEntryStore>(),
                serviceProvider.GetRequiredService<IGamebookStartEntryStore>());
            Assert.NotSame(
                serviceProvider.GetRequiredService<EditorAuthoringService>(),
                serviceProvider.GetRequiredService<EditorAuthoringService>());
            Assert.NotNull(serviceProvider.GetRequiredService<EntryEditorViewModel>());
            Assert.NotNull(serviceProvider.GetRequiredService<MainWindowViewModel>());
            Assert.NotNull(serviceProvider.GetRequiredService<EditorNavigationService>());
            Assert.NotNull(serviceProvider.GetRequiredService<IDialogService>());

            using var context = serviceProvider
                .GetRequiredService<IDbContextFactory<GamebookDbContext>>()
                .CreateDbContext();

            Assert.Equal(
                Path.Combine(baseDirectory, "data", "gamebook.db"),
                Path.GetFullPath(context.Database.GetDbConnection().DataSource));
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
            using var serviceProvider = EditorComposition.CreateServiceProvider(baseDirectory);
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

            Assert.NotEmpty(context.Database.GetAppliedMigrations());
            Assert.Equal(6, loadedEntries.Length);
        }
        finally
        {
            DeleteBaseDirectory(baseDirectory);
        }
    }

    [Fact]
    public void CreateStartupResult_surfaces_initialization_errors()
    {
        DisposableService? disposable = null;
        var serviceProvider = new ServiceCollection()
            .AddSingleton<DisposableService>()
            .BuildServiceProvider();

        var startup = EditorComposition.CreateStartupResult<string>(
            createServiceProvider: () => serviceProvider,
            initializeDatabase: provider =>
            {
                disposable = provider.GetRequiredService<DisposableService>();
                throw new InvalidOperationException("migration failed");
            },
            resolveMainWindow: static _ => "unused");

        Assert.Null(startup.ServiceProvider);
        Assert.Null(startup.ServiceProviderHost);
        Assert.Equal("migration failed", startup.FailureMessage);
        Assert.True(disposable!.IsDisposed);
    }

    [Fact]
    public void CreateStartupResult_async_disposes_async_only_services_without_masking_the_startup_error()
    {
        AsyncOnlyDisposableService? disposable = null;
        var serviceProvider = new ServiceCollection()
            .AddSingleton<AsyncOnlyDisposableService>()
            .BuildServiceProvider();

        var startup = EditorComposition.CreateStartupResult<string>(
            createServiceProvider: () => serviceProvider,
            initializeDatabase: provider =>
            {
                disposable = provider.GetRequiredService<AsyncOnlyDisposableService>();
                throw new InvalidOperationException("migration failed");
            },
            resolveMainWindow: static _ => "unused");

        Assert.Null(startup.ServiceProvider);
        Assert.Null(startup.ServiceProviderHost);
        Assert.Equal("migration failed", startup.FailureMessage);
        Assert.True(disposable!.IsAsyncDisposed);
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
