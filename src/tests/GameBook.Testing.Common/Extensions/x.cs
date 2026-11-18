using GameBook.Testing.Common.CustomAssertions;
using Gamebook.UI;

namespace GameBook.Testing.Common;

public static class DatabaseFilePickerResultExtensions
{
    public static DatabaseFilePickerResultAssertions Should(this DatabaseFilePickerResult instance) =>
        new(instance);
}
