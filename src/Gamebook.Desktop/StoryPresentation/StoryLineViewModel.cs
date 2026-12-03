using Gamebook.Domain.Characters;

namespace Gamebook.Desktop.StoryPresentation;

public sealed record StoryLineViewModel(string? Speaker, string Text, NameColor? Color);
