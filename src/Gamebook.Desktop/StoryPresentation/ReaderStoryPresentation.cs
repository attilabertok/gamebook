using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.StoryPresentation;

public sealed record ReaderStoryPresentation(ImmutableArray<StoryItemViewModel> Items, Option<int> CurrentPassageStartIndex);
