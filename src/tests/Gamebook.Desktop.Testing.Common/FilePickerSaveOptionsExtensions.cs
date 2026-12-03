using Avalonia.Platform.Storage;

namespace Gamebook.Desktop.Testing.Common;

public static class FilePickerSaveOptionsExtensions
{
    public static FilePickerSaveOptionsAssertions Should(this FilePickerSaveOptions instance) =>
        new(instance);
}
