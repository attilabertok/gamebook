namespace Gamebook.UI.Icons;

internal static class IconNames
{
    public static string Resolve(IconSymbol symbol) => symbol switch
    {
        IconSymbol.None => string.Empty,
        IconSymbol.Back => "fa-solid fa-arrow-left",
        IconSymbol.Forward => "fa-solid fa-arrow-right",
        IconSymbol.OpenBook => "fa-solid fa-folder-open",
        IconSymbol.NewEntry => "fa-solid fa-file-circle-plus",
        IconSymbol.Save => "fa-solid fa-floppy-disk",
        IconSymbol.Delete => "fa-solid fa-trash-can",
        IconSymbol.Preview => "fa-solid fa-eye",
        IconSymbol.Play => "fa-solid fa-play",
        IconSymbol.MoveUp => "fa-solid fa-arrow-up",
        IconSymbol.MoveDown => "fa-solid fa-arrow-down",
        IconSymbol.Add => "fa-solid fa-plus",
        IconSymbol.Remove => "fa-solid fa-xmark",
        IconSymbol.Refresh => "fa-solid fa-arrows-rotate",
        IconSymbol.Revert => "fa-solid fa-rotate-left",
        IconSymbol.Mention => "fa-solid fa-at",
        IconSymbol.Warning => "fa-solid fa-triangle-exclamation",
        IconSymbol.Validate => "fa-solid fa-list-check",
        _ => throw new ArgumentOutOfRangeException(nameof(symbol), symbol, "Unknown UI icon."),
    };
}
