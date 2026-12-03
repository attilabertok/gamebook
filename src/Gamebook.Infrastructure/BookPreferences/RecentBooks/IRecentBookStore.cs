namespace Gamebook.Infrastructure.BookPreferences.RecentBooks;

public interface IRecentBookStore
{
    IReadOnlyList<string> Load();

    void Record(string databasePath);
}
