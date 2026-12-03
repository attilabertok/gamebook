using Gamebook.UI;

namespace Gamebook.Desktop.Testing.Common;

public static class DatabaseFilePickerResultExtensions
{
    public static DatabaseFilePickerResultAssertions Should(this DatabaseFilePickerResult instance) =>
        new(instance);
}
