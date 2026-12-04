using Gamebook.UI.BookSelection;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

public static class DatabaseFilePickerResultExtensions
{
    public static DatabaseFilePickerResultAssertions Should(this DatabaseFilePickerResultBase instance) =>
        new(instance);
}
