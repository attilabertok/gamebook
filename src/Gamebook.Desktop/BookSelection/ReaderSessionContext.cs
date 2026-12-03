namespace Gamebook.Desktop.BookSelection;

public sealed record ReaderSessionContext
{
    public ReaderSessionContext(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        DatabasePath = Path.GetFullPath(databasePath);
    }

    public string DatabasePath { get; }

    public string BookDisplayName => Path.GetFileName(DatabasePath);

    public string WindowTitle => $"{BookDisplayName} — Gamebook Reader";
}
