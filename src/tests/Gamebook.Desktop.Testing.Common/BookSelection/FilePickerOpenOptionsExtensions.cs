using Avalonia.Platform.Storage;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

public static class FilePickerOpenOptionsExtensions
{
    public static FilePickerOpenOptionsAssertions Should(this FilePickerOpenOptions instance) =>
        new(instance);
}
