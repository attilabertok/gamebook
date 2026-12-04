using Avalonia.Themes.Fluent;

namespace Gamebook.Desktop.Testing.Common.Editor.Characters;

internal sealed class CharacterWorkspaceTheme : IDisposable
{
    private readonly FluentTheme theme = new();

    public CharacterWorkspaceTheme() => Avalonia.Application.Current!.Styles.Add(theme);

    public void Dispose() => Avalonia.Application.Current!.Styles.Remove(theme);
}
