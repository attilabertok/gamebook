using Avalonia;
using Gamebook.Domain.Foundation;

namespace Gamebook.Desktop.Services;

public sealed record ReaderViewportSnapshot(Vector Offset, Option<int> FocusedChoiceIndex);
