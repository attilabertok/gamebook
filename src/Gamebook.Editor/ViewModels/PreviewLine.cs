using Gamebook.Domain;

namespace Gamebook.Editor.ViewModels;

public sealed record PreviewLine(string? Speaker, string Text, NameColor? Color);
