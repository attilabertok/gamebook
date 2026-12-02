using Gamebook.Testing.Common.CustomAssertions;
using Gamebook.UI;

namespace Gamebook.Testing.Common;

public static class DatabaseFilePickerResultExtensions
{
    public static DatabaseFilePickerResultAssertions Should(this DatabaseFilePickerResult instance) =>
        new(instance);
}
