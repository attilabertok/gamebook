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

    internal RecentBookHistory RecentBooks { get; }

    public static ServiceProvider CreateServiceProvider(string baseDirectory) => Default.BuildDefaultProvider(baseDirectory);

    public static ServiceProvider CreateServiceProviderForDatabase(string databasePath) => Default.BuildBookProvider(databasePath);

    public static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var databasePath = serviceProvider.GetRequiredService<EditorSessionContext>().DatabasePath;
        serviceProvider.GetRequiredService<GamebookStartupDatabase>().Initialize(databasePath);
    }

    public static EditorStartupResultBase<Window> CreateStartupResult(string baseDirectory) =>
        Default.StartDefaultBook(baseDirectory);

    public static EditorStartupResultBase<MainWindow> CreateOpenedDatabaseStartupResult(string databasePath) =>
        Default.OpenBook(databasePath);

    public static EditorStartupResultBase<TWindow> CreateStartupResult<TWindow>(
        Func<ServiceProvider> createServiceProvider,
        Action<IServiceProvider> initializeDatabase,
        Func<IServiceProvider, TWindow> resolveMainWindow) => Default.StartBook(createServiceProvider, initializeDatabase, resolveMainWindow);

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

    internal EditorStartupResultBase<Window> StartDefaultBook(string baseDirectory) =>
        StartBook(
            () => BuildDefaultProvider(baseDirectory),
            InitializeDatabase,
            serviceProvider => (Window)ConfigureMainWindow(serviceProvider));

    internal EditorStartupResultBase<MainWindow> OpenBook(string databasePath) =>
        StartBook(
            () => BuildBookProvider(databasePath),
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

    private EditorStartupResultBase<TWindow> StartBook<TWindow>(
        Func<ServiceProvider> createServiceProvider,
        Action<IServiceProvider> initializeDatabase,
        Func<IServiceProvider, TWindow> resolveMainWindow)
    {
        ArgumentNullException.ThrowIfNull(createServiceProvider);
        ArgumentNullException.ThrowIfNull(initializeDatabase);
        ArgumentNullException.ThrowIfNull(resolveMainWindow);

        ServiceProvider? serviceProvider = null;

        try
        {
            serviceProvider = createServiceProvider();
            initializeDatabase(serviceProvider);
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
                serviceProvider?.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            catch (Exception cleanupException)
            {
                LogStartupCleanupFailure(cleanupException);

                // Preserve the startup exception when cleanup also fails.
            }

            return new EditorStartupResultBase<TWindow>.Failed(exception.GetBaseException().Message);
        }
    }

    private ServiceProvider BuildDefaultProvider(string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

        var databasePath = Path.Combine(baseDirectory, "data", "gamebook.db");
        var dataDirectory = Path.GetDirectoryName(databasePath)
            ?? throw new InvalidOperationException("Could not determine the editor data directory.");
        Directory.CreateDirectory(dataDirectory);

        return BuildBookProvider(databasePath);
    }

    private ServiceProvider BuildBookProvider(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var capturedFeatureFlags = featureFlags.Value;
        var mentionSyntax = ResolveMentionSyntaxAsync(capturedFeatureFlags).GetAwaiter().GetResult();
        var connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ConnectionString;
        var services = new ServiceCollection();
        services.AddSingleton(RecentBooks);
        services.AddSingleton(capturedFeatureFlags);
        services.AddSingleton(typeof(MentionSyntax), mentionSyntax);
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

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });
    }
}
