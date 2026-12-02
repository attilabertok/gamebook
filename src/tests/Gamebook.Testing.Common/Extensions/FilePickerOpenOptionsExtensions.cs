using Avalonia.Platform.Storage;
using Gamebook.Testing.Common.CustomAssertions;

namespace Gamebook.Testing.Common;

public static class FilePickerOpenOptionsExtensions
{
    public static FilePickerOpenOptionsAssertions Should(this FilePickerOpenOptions instance) =>
        new(instance);
}
