namespace Gamebook.UI.BookSelection;

public abstract record DatabaseFilePickerResult
{
    public sealed record Selected(string Path) : DatabaseFilePickerResult;

    public sealed record Cancelled : DatabaseFilePickerResult;

    public sealed record Unavailable : DatabaseFilePickerResult;

    public sealed record NonLocal : DatabaseFilePickerResult;
}
