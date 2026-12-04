using Avalonia.Platform.Storage;
using Gamebook.Infrastructure.BookFiles.Upgrades;
using Gamebook.Infrastructure.BookPreferences.RecentBooks;
using Gamebook.UI.BookSelection;

namespace Gamebook.Desktop.BookSelection;

public sealed class ReaderBookSelectionFactory(GamebookDatabaseUpgradeService upgradeService, RecentBookHistory? recentBooks = null)
{
    public ReaderDatabaseSelectionWorkflow Create(IStorageProvider storageProvider, ReaderSessionContext session) =>
        new(new AvaloniaDatabaseFilePicker(storageProvider), upgradeService, session.DatabasePath, recentBooks);
}
