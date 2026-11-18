using Gamebook.Domain;

namespace Gamebook.UI.Story;

public sealed record StoryLinePresentation(string? Speaker, string Text, NameColor? SpeakerColor);
