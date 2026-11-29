using Avalonia.Platform.Storage;
using Gamebook.Desktop.ViewModels;
using Gamebook.Infrastructure.Persistence;
using Gamebook.UI;

namespace Gamebook.Desktop;

public sealed class ReaderBookSelectionFactory(GamebookDatabaseUpgradeService upgradeService, RecentBookHistory? recentBooks = null)
{
    public ReaderDatabaseSelectionWorkflow Create(IStorageProvider storageProvider, ReaderSessionContext session) =>
        new(new AvaloniaDatabaseFilePicker(storageProvider), upgradeService, session.DatabasePath, recentBooks);
}
