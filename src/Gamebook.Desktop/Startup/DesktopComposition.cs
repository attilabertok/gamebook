using Gamebook.Application.Reading;
using Gamebook.Desktop.BookSelection;
using Gamebook.Desktop.Dialogs;
using Gamebook.Desktop.Navigation;
using Gamebook.Desktop.Reading;
using Gamebook.Desktop.StartingEntry;
using Gamebook.Domain.Characters;
using Gamebook.Infrastructure;
using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.BookFiles.Startup;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI.FeatureFlags;
using Gamebook.UI.Operations;
using Gamebook.UI.Windowing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FeatureManagement;

namespace Gamebook.Desktop.Startup;

internal sealed partial class DesktopComposition
{
    private readonly Lazy<IFeatureDefinitionProvider> featureFlags;
    private readonly Action<IServiceProvider> databaseInitializer;
    private readonly Action<IServiceCollection>? configureServices;
    private readonly Lazy<Task<MentionSyntax>> mentionSyntax;

    internal RecentBookHistory RecentBooks { get; }

    public static Task<ServiceProvider> CreateServiceProviderAsync(string baseDirectory) => Default.BuildDefaultProviderAsync(baseDirectory);

    public static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var databasePath = serviceProvider.GetRequiredService<ReaderSessionContext>().DatabasePath;
        serviceProvider.GetRequiredService<GamebookStartupDatabase>().Initialize(databasePath);
    }

    public static Task<DesktopStartupResultBase<Window>> CreateStartupResultAsync(string baseDirectory) =>
        Default.StartDefaultBookAsync(baseDirectory);

    public static Task<DesktopStartupResultBase<MainWindow>> CreateOpenedDatabaseStartupResultAsync(string databasePath) =>
        Default.OpenBookAsync(databasePath);

    public static Window CreateStartupFailureWindow(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var window = new UI.Dialogs.WindowFactory().Create<UI.Dialogs.MessageDialog>();
        window.Configure(new UI.Dialogs.MessageRequest(
            "Gamebook Reader",
            $"The reader could not start.{Environment.NewLine}{message}",
            "Close"));
        window.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return window;
    }

    internal static Task<ServiceProvider> CreateServiceProviderAsync(
        string baseDirectory,
        Func<IFeatureDefinitionProvider> captureFeatureFlags)
    {
        ArgumentNullException.ThrowIfNull(captureFeatureFlags);
        return new DesktopComposition(captureFeatureFlags).BuildDefaultProviderAsync(baseDirectory);
    }

    internal static Task<DesktopStartupResultBase<TWindow>> CreateStartupResultAsync<TWindow>(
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

    internal Task<DesktopStartupResultBase<Window>> StartDefaultBookAsync(
        string baseDirectory,
        CancellationToken cancellationToken = default) =>
        StartBookAsync(
            () => BuildDefaultProviderAsync(baseDirectory, cancellationToken),
            databaseInitializer,
            static Window (serviceProvider) => serviceProvider.GetRequiredService<MainWindow>());

    internal Task<DesktopStartupResultBase<MainWindow>> OpenBookAsync(
        string databasePath,
        CancellationToken cancellationToken = default) =>
        StartBookAsync(
            () => BuildBookProviderAsync(databasePath, cancellationToken),
            static _ => { },
            static serviceProvider => serviceProvider.GetRequiredService<MainWindow>());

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

    private async Task<DesktopStartupResultBase<TWindow>> StartBookAsync<TWindow>(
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
            return new DesktopStartupResultBase<TWindow>.Ready(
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
            }

            return new DesktopStartupResultBase<TWindow>.Failed(exception.GetBaseException().Message);
        }
    }

    private async Task<ServiceProvider> BuildDefaultProviderAsync(
        string baseDirectory,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

        var databasePath = Path.Combine(baseDirectory, "data", "gamebook.db");
        var dataDirectory = Path.GetDirectoryName(databasePath)
            ?? throw new InvalidOperationException("Could not determine the desktop data directory.");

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
        services.AddSingleton(new ReaderSessionContext(databasePath));
        logging.RegisterBookLogging(services, databasePath);
        services.AddSingleton<IBusyStateCapabilityFactory, BusyStateCapabilityFactory>();
        services.AddDbContextFactory<GamebookDbContext>(
            options => options.UseSqlite(connectionString),
            ServiceLifetime.Transient);
        services.AddReaderStorage();
        services.AddTransient<ReaderController>();
        services.AddTransient<SampleDataSeeder>();
        services.AddTransient<GamebookDatabaseUpgradeService>();
        services.AddTransient<ReaderBookSelectionFactory>();
        services.AddTransient<GamebookDatabaseCreator>();
        services.AddTransient<GamebookStartupDatabase>();
        services.AddTransient<ReaderStartupWorkflow>();
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<IRestartConfirmationService, RestartConfirmationService>();
        services.AddSingleton<UI.Dialogs.IWindowFactory, UI.Dialogs.WindowFactory>();
        services.AddSingleton<UI.Dialogs.IDialogHost, UI.Dialogs.DialogHost>();
        services.AddTransient<IErrorDialogService, ErrorDialogService>();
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
