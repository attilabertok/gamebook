using Gamebook.Domain.Characters;

namespace Gamebook.Editor.ViewModels;

public sealed record PreviewLine(string? Speaker, string Text, NameColor? Color);
