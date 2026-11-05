using System.Collections.Immutable;

namespace Gamebook.Desktop.ViewModels;

public sealed record StoryItemViewModel(bool IsChoice, ImmutableArray<StoryLineViewModel> Lines);
