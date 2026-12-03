using Gamebook.Domain.Characters;

namespace Gamebook.Editor.Preview;

public sealed record PreviewLine(string? Speaker, string Text, NameColor? Color);
