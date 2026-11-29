using Gamebook.Desktop.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Gamebook.Desktop;

internal sealed partial class DesktopComposition(Func<IFeatureDefinitionProvider> captureFeatureFlags)
{
    private readonly Lazy<IFeatureDefinitionProvider> featureFlags = new(captureFeatureFlags);

    internal static DesktopComposition ForProcess { get; } = new(CaptureProcessFeatureFlags);

    internal RecentBookHistory RecentBooks { get; } = new(RecentBookApplication.Reader);

    public static ServiceProvider CreateServiceProvider(string baseDirectory) => ForProcess.BuildDefaultProvider(baseDirectory);

    public static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var databasePath = serviceProvider.GetRequiredService<ReaderSessionContext>().DatabasePath;
        serviceProvider.GetRequiredService<GamebookStartupDatabase>().Initialize(databasePath);
    }

    public static DesktopStartupResult<Window> CreateStartupResult(string baseDirectory) => ForProcess.StartDefaultBook(baseDirectory);

    public static DesktopStartupResult<MainWindow> CreateOpenedDatabaseStartupResult(string databasePath) =>
        ForProcess.OpenBook(databasePath);

    public static Window CreateStartupFailureWindow(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var window = new Gamebook.UI.Dialogs.WindowFactory().Create<Gamebook.UI.Dialogs.MessageDialog>();
        window.Configure(new Gamebook.UI.Dialogs.MessageRequest(
            "Gamebook Reader",
            $"The reader could not start.{Environment.NewLine}{message}",
            "Close"));
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return window;
    }

    internal static DesktopStartupResult<TWindow> CreateStartupResult<TWindow>(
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
            return new DesktopStartupResult<TWindow>.Ready(
                serviceProvider,
                new ServiceProviderHost(serviceProvider, windowLifetime),
                window);
        }
        catch (Exception exception)
        {
            LogStartupFailure(exception);
            serviceProvider?.Dispose();
            return new DesktopStartupResult<TWindow>.Failed(exception.GetBaseException().Message);
        }
    }

    internal DesktopStartupResult<Window> StartDefaultBook(string baseDirectory) =>
        CreateStartupResult(
            () => BuildDefaultProvider(baseDirectory),
            InitializeDatabase,
            static Window (serviceProvider) => serviceProvider.GetRequiredService<MainWindow>());

    internal DesktopStartupResult<MainWindow> OpenBook(string databasePath) =>
        CreateStartupResult(
            () => BuildBookProvider(databasePath),
            static _ => { },
            static serviceProvider => serviceProvider.GetRequiredService<MainWindow>());

    private ServiceProvider BuildDefaultProvider(string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

        var databasePath = Path.Combine(baseDirectory, "data", "gamebook.db");
        var dataDirectory = Path.GetDirectoryName(databasePath)
            ?? throw new InvalidOperationException("Could not determine the desktop data directory.");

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
        services.AddSingleton(new ReaderSessionContext(databasePath));
        ConfigureLogging(services, databasePath);
        services.AddSingleton<IBusyStateCapabilityFactory, BusyStateCapabilityFactory>();
        services.AddDbContextFactory<GamebookDbContext>(
            options => options.UseSqlite(connectionString),
            ServiceLifetime.Transient);
        services.AddTransient<IEntrySource, EfEntrySource>();
        services.AddTransient<ICharacterSource, EfCharacterSource>();
        services.AddTransient<IGamebookStartEntryStore, EfGamebookStartEntryStore>();
        services.AddTransient<ReaderController>();
        services.AddTransient<SampleDataSeeder>();
        services.AddTransient<GamebookDatabaseUpgradeService>();
        services.AddTransient<ReaderBookSelectionFactory>();
        services.AddTransient<GamebookDatabaseCreator>();
        services.AddTransient<GamebookStartupDatabase>();
        services.AddTransient<ReaderStartupWorkflow>();
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<IRestartConfirmationService, RestartConfirmationService>();
        services.AddSingleton<Gamebook.UI.Dialogs.IWindowFactory, Gamebook.UI.Dialogs.WindowFactory>();
        services.AddSingleton<Gamebook.UI.Dialogs.IDialogHost, Gamebook.UI.Dialogs.DialogHost>();
        services.AddTransient<IErrorDialogService, ErrorDialogService>();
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
