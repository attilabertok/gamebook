using Avalonia.Platform.Storage;

namespace Gamebook.Desktop.Testing.Common;

public static class FilePickerOpenOptionsExtensions
{
    public static FilePickerOpenOptionsAssertions Should(this FilePickerOpenOptions instance) =>
        new(instance);
}
