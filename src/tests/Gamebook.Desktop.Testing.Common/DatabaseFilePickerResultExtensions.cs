using Gamebook.UI.BookSelection;

namespace Gamebook.Desktop.Testing.Common;

public static class DatabaseFilePickerResultExtensions
{
    public static DatabaseFilePickerResultAssertions Should(this DatabaseFilePickerResult instance) =>
        new(instance);
}
