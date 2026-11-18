using System.Collections.Immutable;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.ViewModels;

public sealed record ReaderStoryPresentation(ImmutableArray<StoryItemViewModel> Items, Option<int> CurrentPassageStartIndex);
