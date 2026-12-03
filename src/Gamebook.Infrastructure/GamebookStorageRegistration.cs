using Gamebook.Application.Authoring;
using Gamebook.Application.Reading;
using Gamebook.Application.StartingEntry;
using Gamebook.Infrastructure.Authoring;
using Gamebook.Infrastructure.Reading;
using Gamebook.Infrastructure.StartingEntry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Gamebook.Infrastructure;

public static class GamebookStorageRegistration
{
    public static void AddReaderStorage(this IServiceCollection services)
    {
        services.AddTransient<EfEntryQueries>();
        services.AddTransient<IEntrySource>(provider => new EfEntrySource(
            provider.GetRequiredService<EfEntryQueries>(),
            provider.GetRequiredService<ILogger<EfEntrySource>>()));
        services.AddTransient<EfCharacterQueries>();
        services.AddTransient<ICharacterSource>(provider => new EfCharacterSource(
            provider.GetRequiredService<EfCharacterQueries>(),
            provider.GetRequiredService<ILogger<EfCharacterSource>>()));
        AddStartEntryStore(services);
    }

    public static void AddEditorStorage(this IServiceCollection services)
    {
        services.AddTransient<EfAuthoringPersistence>();
        services.AddTransient<IGamebookStore>(provider => new EfGamebookStore(
            provider.GetRequiredService<EfAuthoringPersistence>(),
            provider.GetRequiredService<ILogger<EfGamebookStore>>()));
        AddStartEntryStore(services);
    }

    private static void AddStartEntryStore(IServiceCollection services)
    {
        services.AddTransient<EfStartEntryPersistence>();
        services.AddTransient<IGamebookStartEntryStore>(provider => new EfGamebookStartEntryStore(
            provider.GetRequiredService<EfStartEntryPersistence>(),
            provider.GetRequiredService<ILogger<EfGamebookStartEntryStore>>()));
    }
}
