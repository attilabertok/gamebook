using Gamebook.Domain.Characters;

namespace Gamebook.UI.Story;

public sealed record StoryLinePresentation(string? Speaker, string Text, NameColor? SpeakerColor);
