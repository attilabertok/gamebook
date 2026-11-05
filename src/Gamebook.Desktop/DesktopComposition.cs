using Avalonia.Layout;
using Avalonia.Media;
using Gamebook.Desktop.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace Gamebook.Desktop;

internal static class DesktopComposition
{
    public static ServiceProvider CreateServiceProvider(string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

        var databasePath = Path.Combine(baseDirectory, "data", "gamebook.db");
        var dataDirectory = Path.GetDirectoryName(databasePath)
            ?? throw new InvalidOperationException("Could not determine the desktop data directory.");

        Directory.CreateDirectory(dataDirectory);

        return CreateServiceProviderForDatabase(databasePath);
    }

    public static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        serviceProvider.GetRequiredService<DatabaseInitializer>().Initialize();
        serviceProvider.GetRequiredService<SampleDataSeeder>().Seed();
    }

    public static DesktopStartupResult<Window> CreateStartupResult(string baseDirectory)
    {
        Log.Logger.Information("Service provider created successfully for base directory: {BaseDirectory}", baseDirectory);
        return CreateStartupResult(
            () => CreateServiceProvider(baseDirectory),
            InitializeDatabase,
            static Window (serviceProvider) => serviceProvider.GetRequiredService<MainWindow>());
    }

    public static DesktopStartupResult<MainWindow> CreateOpenedDatabaseStartupResult(string databasePath) =>
        CreateStartupResult(
            () => CreateServiceProviderForDatabase(databasePath),
            static _ => { },
            static serviceProvider => serviceProvider.GetRequiredService<MainWindow>());

    public static Window CreateStartupFailureWindow(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var window = new Window
        {
            Title = "Gamebook Reader",
            Width = 440,
            Height = 220,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };

        var closeButton = new Button
        {
            Content = "Close",
            IsDefault = true,
            MinWidth = 96,
        };
        closeButton.Click += (_, _) => window.Close();

        window.Content = new StackPanel
        {
            Margin = new Avalonia.Thickness(16),
            Spacing = 16,
            Children =
            {
                new TextBlock
                {
                    Text = "The reader could not start.",
                    FontWeight = FontWeight.SemiBold,
                },
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap,
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children =
                    {
                        closeButton,
                    },
                },
            },
        };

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
            return DesktopStartupResult<TWindow>.Success(
                serviceProvider,
                new ServiceProviderHost(serviceProvider, windowLifetime),
                window);
        }
        catch (Exception exception)
        {
            serviceProvider?.Dispose();
            return DesktopStartupResult<TWindow>.Failure(exception.GetBaseException().Message);
        }
    }

    private static ServiceProvider CreateServiceProviderForDatabase(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSerilog(Log.Logger, dispose: false);
        services.AddSingleton<IBusyStateCapabilityFactory, BusyStateCapabilityFactory>();
        services.AddDbContextFactory<GamebookDbContext>(
            options => options.UseSqlite($"Data Source={databasePath}"),
            ServiceLifetime.Transient);
        services.AddTransient<IEntrySource, EfEntrySource>();
        services.AddTransient<ICharacterSource, EfCharacterSource>();
        services.AddTransient<IGamebookStartEntryStore, EfGamebookStartEntryStore>();
        services.AddTransient<ReaderController>();
        services.AddTransient<DatabaseInitializer>();
        services.AddTransient<SampleDataSeeder>();
        services.AddTransient<GamebookDatabaseValidator>();
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<IRestartConfirmationService, RestartConfirmationService>();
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
