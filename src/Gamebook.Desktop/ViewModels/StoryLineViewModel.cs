using Gamebook.Domain;

namespace Gamebook.Desktop.ViewModels;

public sealed record StoryLineViewModel(string? Speaker, string Text, NameColor? Color);
