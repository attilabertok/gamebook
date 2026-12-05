using Avalonia.Controls;
using Gamebook.Application.Authoring;
using Gamebook.Application.Authoring.Entries;
using Gamebook.Domain.Characters;
using Gamebook.Editor.BookSelection;
using Gamebook.Editor.Characters;
using Gamebook.Editor.Dialogs;
using Gamebook.Editor.Drafts;
using Gamebook.Editor.Entries;
using Gamebook.Editor.Navigation;
using Gamebook.Editor.Workspace;
using Gamebook.Infrastructure;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.BookFiles.Startup;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI.FeatureFlags;
using Gamebook.UI.Windowing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Gamebook.Editor.Startup;

public sealed partial class EditorComposition
{
    private readonly Lazy<IFeatureDefinitionProvider> featureFlags;
    private readonly Action<IServiceProvider> databaseInitializer;
    private readonly Action<IServiceCollection>? configureServices;
    private readonly Lazy<Task<MentionSyntax>> mentionSyntax;

    internal RecentBookHistory RecentBooks { get; }

    public static Task<ServiceProvider> CreateServiceProviderAsync(string baseDirectory) => Default.BuildDefaultProviderAsync(baseDirectory);

    public static Task<ServiceProvider> CreateServiceProviderForDatabaseAsync(string databasePath) =>
        Default.BuildBookProviderAsync(databasePath);

    public static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var databasePath = serviceProvider.GetRequiredService<EditorSessionContext>().DatabasePath;
        serviceProvider.GetRequiredService<GamebookStartupDatabase>().Initialize(databasePath);
    }

    public static Task<EditorStartupResultBase<Window>> CreateStartupResultAsync(string baseDirectory) =>
        Default.StartDefaultBookAsync(baseDirectory);

    public static Task<EditorStartupResultBase<MainWindow>> CreateOpenedDatabaseStartupResultAsync(string databasePath) =>
        Default.OpenBookAsync(databasePath);

    public static Task<EditorStartupResultBase<TWindow>> CreateStartupResultAsync<TWindow>(
        Func<ServiceProvider> createServiceProvider,
        Action<IServiceProvider> initializeDatabase,
        Func<IServiceProvider, TWindow> resolveMainWindow)
    {
        ArgumentNullException.ThrowIfNull(createServiceProvider);
        return Default.StartBookAsync(
            () => Task.FromResult(createServiceProvider()),
            initializeDatabase,
            resolveMainWindow);
    }

    public static Window CreateStartupFailureWindow(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var window = new UI.Dialogs.WindowFactory().Create<UI.Dialogs.MessageDialog>();
        window.Configure(new UI.Dialogs.MessageRequest(
            "Gamebook Editor",
            $"The editor could not start.{Environment.NewLine}{message}",
            "Close"));
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return window;
    }

    internal static Task<ServiceProvider> CreateServiceProviderAsync(
        string baseDirectory,
        Func<IFeatureDefinitionProvider> captureFeatureFlags)
    {
        ArgumentNullException.ThrowIfNull(captureFeatureFlags);
        return new EditorComposition(captureFeatureFlags).BuildDefaultProviderAsync(baseDirectory);
    }

    internal Task<EditorStartupResultBase<Window>> StartDefaultBookAsync(
        string baseDirectory,
        CancellationToken cancellationToken = default) =>
        StartBookAsync(
            () => BuildDefaultProviderAsync(baseDirectory, cancellationToken),
            databaseInitializer,
            serviceProvider => (Window)ConfigureMainWindow(serviceProvider));

    internal Task<EditorStartupResultBase<MainWindow>> OpenBookAsync(
        string databasePath,
        CancellationToken cancellationToken = default) =>
        StartBookAsync(
            () => BuildBookProviderAsync(databasePath, cancellationToken),
            static _ => { },
            ConfigureMainWindow);

    private static async Task<MentionSyntax> ResolveMentionSyntaxAsync(IFeatureDefinitionProvider definitions)
    {
        var services = new ServiceCollection();
        services.AddSingleton(definitions);
        services.AddFeatureManagement();
        await using var provider = services.BuildServiceProvider();
        var enabled = await provider.GetRequiredService<IVariantFeatureManager>()
            .IsEnabledAsync(FeatureFlagRegistry.CharacterMentionAliases, CancellationToken.None)
            .ConfigureAwait(false);
        return enabled ? MentionSyntax.Aliases : MentionSyntax.Legacy;
    }

    private static MainWindow ConfigureMainWindow(IServiceProvider serviceProvider)
    {
        var window = serviceProvider.GetRequiredService<MainWindow>();
        window.ConfigureFeatureManager(serviceProvider.GetRequiredService<IVariantFeatureManager>());
        return window;
    }

    private async Task<EditorStartupResultBase<TWindow>> StartBookAsync<TWindow>(
        Func<Task<ServiceProvider>> createServiceProvider,
        Action<IServiceProvider> initializeDatabase,
        Func<IServiceProvider, TWindow> resolveMainWindow)
    {
        ArgumentNullException.ThrowIfNull(createServiceProvider);
        ArgumentNullException.ThrowIfNull(initializeDatabase);
        ArgumentNullException.ThrowIfNull(resolveMainWindow);

        ServiceProvider? serviceProvider = null;

        try
        {
            // Provider construction and database initialization block, so keep them off the UI thread.
            var created = await Task.Run(createServiceProvider);
            serviceProvider = created;
            await Task.Run(() => initializeDatabase(created));
            var window = resolveMainWindow(serviceProvider);
            var windowLifetime = serviceProvider.GetRequiredService<IWindowOperationLifetime>();
            LogStartupCompleted();
            return new EditorStartupResultBase<TWindow>.Ready(
                serviceProvider,
                new ServiceProviderHost(serviceProvider, windowLifetime),
                window);
        }
        catch (Exception exception)
        {
            LogStartupFailure(exception);
            try
            {
                if (serviceProvider is not null)
                {
                    await serviceProvider.DisposeAsync();
                }
            }
            catch (Exception cleanupException)
            {
                LogStartupCleanupFailure(cleanupException);

                // Preserve the startup exception when cleanup also fails.
            }

            return new EditorStartupResultBase<TWindow>.Failed(exception.GetBaseException().Message);
        }
    }

    private async Task<ServiceProvider> BuildDefaultProviderAsync(
        string baseDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

        var databasePath = Path.Combine(baseDirectory, "data", "gamebook.db");
        var dataDirectory = Path.GetDirectoryName(databasePath)
            ?? throw new InvalidOperationException("Could not determine the editor data directory.");
        Directory.CreateDirectory(dataDirectory);

        return await BuildBookProviderAsync(databasePath, cancellationToken);
    }

    private async Task<ServiceProvider> BuildBookProviderAsync(
        string databasePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var capturedFeatureFlags = featureFlags.Value;
        var capturedMentionSyntax = await mentionSyntax.Value.WaitAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ConnectionString;
        var services = new ServiceCollection();
        services.AddSingleton(RecentBooks);
        services.AddSingleton(capturedFeatureFlags);
        services.AddSingleton(typeof(MentionSyntax), capturedMentionSyntax);
        services.AddFeatureManagement();
        logging.RegisterBookLogging(services, databasePath);
        services.AddSingleton(new EditorSessionContext(Path.GetFullPath(databasePath)));
        services.AddDbContextFactory<GamebookDbContext>(
            options => options.UseSqlite(connectionString),
            ServiceLifetime.Transient);
        services.AddEditorStorage();
        services.AddTransient<EditorAuthoringService>();
        services.AddTransient<IEntryWriter, LoggingEntryWriter>();
        services.AddTransient<SampleDataSeeder>();
        services.AddTransient<GamebookDatabaseUpgradeService>();
        services.AddTransient<GamebookDatabaseCreator>();
        services.AddTransient(provider => EditorDatabaseSelectionWorkflow.CreateWindowFactory(
            provider.GetRequiredService<GamebookDatabaseUpgradeService>(),
            provider.GetRequiredService<GamebookDatabaseCreator>(),
            provider.GetRequiredService<RecentBookHistory>()));
        services.AddTransient<GamebookStartupDatabase>();
        services.AddSingleton<EntryEditorViewModel>();
        services.AddSingleton<CharactersViewModel>();
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<EditorNavigationService>();
        services.AddTransient<IDialogService, DialogService>();
        services.AddSingleton<IEditorDialogFactory, EditorDialogFactory>();
        services.AddSingleton<UI.Dialogs.IWindowFactory, UI.Dialogs.WindowFactory>();
        services.AddSingleton<UI.Dialogs.IDialogHost, UI.Dialogs.DialogHost>();
        services.AddTransient<IEditorDraftConfirmationService, EditorDraftConfirmationService>();
        services.AddTransient<UiOperationGuard>();
        services.AddSingleton<IWindowOperationLifetime, WindowOperationLifetime>();
        services.AddTransient<MainWindow>();

        configureServices?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }
}
