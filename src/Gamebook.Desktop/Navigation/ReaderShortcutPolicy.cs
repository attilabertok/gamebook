using Avalonia.Input;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Navigation;

public static class ReaderShortcutPolicy
{
    public static Option<ReaderActionKind> Resolve(Key key, KeyModifiers modifiers) =>
        (Key: key, Modifiers: modifiers) switch
        {
            (Key.O, KeyModifiers.Control) => Option<ReaderActionKind>.Some(ReaderActionKind.OpenBook),
            (Key.R, KeyModifiers.Control) => Option<ReaderActionKind>.Some(ReaderActionKind.Restart),
            (Key.Left, KeyModifiers.Alt) => Option<ReaderActionKind>.Some(ReaderActionKind.Back),
            (Key.Right, KeyModifiers.Alt) => Option<ReaderActionKind>.Some(ReaderActionKind.Forward),
            _ => Option<ReaderActionKind>.None(),
        };
}
