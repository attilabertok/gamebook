using Gamebook.UI;

namespace Gamebook.Desktop.Tests;

public static class DatabaseFilePickerResultExtensions
{
    public static DatabaseFilePickerResultAssertions Should(this DatabaseFilePickerResult instance) =>
        new(instance);
}
