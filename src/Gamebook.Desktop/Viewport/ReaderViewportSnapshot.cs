using Avalonia;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Viewport;

public sealed record ReaderViewportSnapshot(Vector Offset, Option<int> FocusedChoiceIndex);
