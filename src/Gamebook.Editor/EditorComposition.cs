using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Gamebook.Application;
using Gamebook.Application.Authoring;
using Gamebook.Editor.Services;
using Gamebook.Editor.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gamebook.Editor;

public static class EditorComposition
{
    public static ServiceProvider CreateServiceProvider(string baseDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);

        var databasePath = Path.Combine(baseDirectory, "data", "gamebook.db");
        var dataDirectory = Path.GetDirectoryName(databasePath)
            ?? throw new InvalidOperationException("Could not determine the editor data directory.");
        Directory.CreateDirectory(dataDirectory);

        return CreateServiceProviderForDatabase(databasePath);
    }

    public static ServiceProvider CreateServiceProviderForDatabase(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        var services = new ServiceCollection();
        services.AddDbContextFactory<GamebookDbContext>(
            options => options.UseSqlite($"Data Source={databasePath}"),
            ServiceLifetime.Transient);
        services.AddTransient<IGamebookStore, EfGamebookStore>();
        services.AddTransient<IGamebookStartEntryStore, EfGamebookStartEntryStore>();
        services.AddTransient<EditorAuthoringService>();
        services.AddTransient<DatabaseInitializer>();
        services.AddTransient<SampleDataSeeder>();
        services.AddTransient<GamebookDatabaseValidator>();
        services.AddTransient<GamebookDatabaseCreator>();
        services.AddSingleton<EntryEditorViewModel>();
        services.AddTransient<MainWindowViewModel>();
        services.AddTransient<EditorNavigationService>();
        services.AddTransient<IDialogService, DialogService>();
        services.AddTransient<IEditorDraftConfirmationService, EditorDraftConfirmationService>();
        services.AddTransient<UiOperationGuard>();
        services.AddSingleton<IEditorWindowOperationLifetime, EditorWindowOperationLifetime>();
        services.AddTransient<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    public static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        serviceProvider.GetRequiredService<DatabaseInitializer>().Initialize();
        serviceProvider.GetRequiredService<SampleDataSeeder>().Seed();
    }

    public static EditorStartupResult<Window> CreateStartupResult(string baseDirectory) =>
        CreateStartupResult(
            () => CreateServiceProvider(baseDirectory),
            InitializeDatabase,
            static serviceProvider => (Window)serviceProvider.GetRequiredService<MainWindow>());

    public static EditorStartupResult<MainWindow> CreateOpenedDatabaseStartupResult(string databasePath) =>
        CreateStartupResult(
            () => CreateServiceProviderForDatabase(databasePath),
            static _ => { },
            static serviceProvider => serviceProvider.GetRequiredService<MainWindow>());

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
            var windowLifetime = serviceProvider.GetRequiredService<IEditorWindowOperationLifetime>();
            return EditorStartupResult<TWindow>.Success(
                serviceProvider,
                new EditorServiceProviderHost(serviceProvider, windowLifetime),
                window);
        }
        catch (Exception exception)
        {
            try
            {
                serviceProvider?.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            catch
            {
                // Preserve the startup exception when cleanup also fails.
            }

            return EditorStartupResult<TWindow>.Failure(exception.GetBaseException().Message);
        }
    }

    public static Window CreateStartupFailureWindow(string message)
    {
        ArgumentNullException.ThrowIfNull(message);

        var window = new Window
        {
            Title = "Gamebook Editor",
            Width = 440,
            Height = 220,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };
        var closeButton = new Button
        {
            Content = "Close",
            IsDefault = true,
            MinWidth = 96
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
                    Text = "The editor could not start.",
                    FontWeight = FontWeight.SemiBold
                },
                new TextBlock
                {
                    Text = message,
                    TextWrapping = TextWrapping.Wrap
                },
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { closeButton }
                }
            }
        };

        return window;
    }
}

public sealed record EditorStartupResult<TWindow>(
    ServiceProvider? ServiceProvider,
    EditorServiceProviderHost? ServiceProviderHost,
    TWindow? Window,
    string? FailureMessage)
{
    public bool Succeeded => ServiceProviderHost is not null;

    public static EditorStartupResult<TWindow> Success(
        ServiceProvider serviceProvider,
        EditorServiceProviderHost serviceProviderHost,
        TWindow window)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(serviceProviderHost);
        return new EditorStartupResult<TWindow>(serviceProvider, serviceProviderHost, window, null);
    }

    public static EditorStartupResult<TWindow> Failure(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new EditorStartupResult<TWindow>(null, null, default, message);
    }
}
