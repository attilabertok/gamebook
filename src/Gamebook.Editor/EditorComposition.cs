using Avalonia.Controls;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Gamebook.Editor;

public sealed partial class EditorComposition
{
    private readonly Lazy<IFeatureDefinitionProvider> featureFlags;

    internal EditorComposition(Func<IFeatureDefinitionProvider> captureFeatureFlags)
    {
        featureFlags = new(captureFeatureFlags);
    }

    internal static EditorComposition ForProcess { get; } = new(CaptureProcessFeatureFlags);

    internal RecentBookHistory RecentBooks { get; } = new(RecentBookApplication.Editor);

    public static ServiceProvider CreateServiceProvider(string baseDirectory) => ForProcess.BuildDefaultProvider(baseDirectory);

    public static ServiceProvider CreateServiceProviderForDatabase(string databasePath) => ForProcess.BuildBookProvider(databasePath);

    public static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var databasePath = serviceProvider.GetRequiredService<EditorSessionContext>().DatabasePath;
        serviceProvider.GetRequiredService<GamebookStartupDatabase>().Initialize(databasePath);
    }

    public static EditorStartupResult<Window> CreateStartupResult(string baseDirectory) =>
        ForProcess.StartDefaultBook(baseDirectory);

    public static EditorStartupResult<MainWindow> CreateOpenedDatabaseStartupResult(string databasePath) =>
        ForProcess.OpenBook(databasePath);

    public static EditorStartupResult<TWindow> CreateStartupResult<TWindow>(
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
            return new EditorStartupResult<TWindow>.Ready(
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

            return new EditorStartupResult<TWindow>.Failed(exception.GetBaseException().Message);
        }
    }

    public static Window CreateStartupFailureWindow(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var window = new Gamebook.UI.Dialogs.WindowFactory().Create<Gamebook.UI.Dialogs.MessageDialog>();
        window.Configure(new Gamebook.UI.Dialogs.MessageRequest(
            "Gamebook Editor",
            $"The editor could not start.{Environment.NewLine}{message}",
            "Close"));
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return window;
    }

    internal EditorStartupResult<Window> StartDefaultBook(string baseDirectory) =>
        CreateStartupResult(
            () => BuildDefaultProvider(baseDirectory),
            InitializeDatabase,
            static serviceProvider => (Window)serviceProvider.GetRequiredService<MainWindow>());

    internal EditorStartupResult<MainWindow> OpenBook(string databasePath) =>
        CreateStartupResult(
            () => BuildBookProvider(databasePath),
            static _ => { },
            static serviceProvider => serviceProvider.GetRequiredService<MainWindow>());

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

        var connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ConnectionString;
        var services = new ServiceCollection();
        services.AddSingleton(RecentBooks);
        services.AddSingleton(featureFlags.Value);
        services.AddFeatureManagement();
        ConfigureLogging(services, databasePath);
        services.AddSingleton(new EditorSessionContext(Path.GetFullPath(databasePath)));
        services.AddDbContextFactory<GamebookDbContext>(
            options => options.UseSqlite(connectionString),
            ServiceLifetime.Transient);
        services.AddTransient<IGamebookStore, EfGamebookStore>();
        services.AddTransient<IGamebookStartEntryStore, EfGamebookStartEntryStore>();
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
        services.AddSingleton<Gamebook.UI.Dialogs.IWindowFactory, Gamebook.UI.Dialogs.WindowFactory>();
        services.AddSingleton<Gamebook.UI.Dialogs.IDialogHost, Gamebook.UI.Dialogs.DialogHost>();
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
