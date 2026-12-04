namespace Gamebook.UI.BookSelection;

public abstract record DatabaseFilePickerResultBase
{
    public sealed record Selected(string Path) : DatabaseFilePickerResultBase;

    public sealed record Cancelled : DatabaseFilePickerResultBase;

    public sealed record Unavailable : DatabaseFilePickerResultBase;

    public sealed record NonLocal : DatabaseFilePickerResultBase;
}
