namespace Gamebook.Editor.BookSelection;

public sealed record EditorSessionContext(string DatabasePath)
{
    public string BookDisplayName => Path.GetFileName(DatabasePath);

    public string WindowTitle => $"{BookDisplayName} — Gamebook Editor";
}
