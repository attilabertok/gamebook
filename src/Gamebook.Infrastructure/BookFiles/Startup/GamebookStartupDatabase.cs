using Gamebook.Infrastructure.BookFiles.Creation;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookFiles.Validation;

namespace Gamebook.Infrastructure.BookFiles.Startup;

public sealed class GamebookStartupDatabase(
    GamebookDatabaseCreator creator,
    GamebookDatabaseUpgradeService upgradeService,
    SampleDataSeeder sampleDataSeeder)
{
    public void Initialize(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);

        // Avalonia calls startup synchronously on its UI thread. Run the async workflow without its context.
        Task.Run(() => InitializeAsync(databasePath)).GetAwaiter().GetResult();
    }

    private async Task InitializeAsync(string databasePath)
    {
        await PrepareDatabaseAsync(databasePath);
        await sampleDataSeeder.Seed(CancellationToken.None);
    }

    private async Task PrepareDatabaseAsync(string databasePath)
    {
        if (!File.Exists(databasePath))
        {
            switch (await creator.Create(databasePath))
            {
                case GamebookDatabaseCreationResultBase.Created:
                    return;
                case GamebookDatabaseCreationResultBase.Failed { Error: GamebookDatabaseAlreadyExists }:
                    // Another process published a database at this path. Validate it before seeding.
                    break;
                case GamebookDatabaseCreationResultBase.Failed failed:
                    throw new InvalidOperationException(failed.Error.Message);
            }
        }

        if (await upgradeService.PrepareForStartupAsync(databasePath) is GamebookDatabaseValidationResultBase.Invalid invalid)
        {
            throw new InvalidOperationException(invalid.Error.Message);
        }
    }
}
