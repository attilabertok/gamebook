using Avalonia.Platform.Storage;

namespace Gamebook.Desktop.Tests;

public static class FilePickerOpenOptionsExtensions
{
    public static FilePickerOpenOptionsAssertions Should(this FilePickerOpenOptions instance) =>
        new(instance);
}
