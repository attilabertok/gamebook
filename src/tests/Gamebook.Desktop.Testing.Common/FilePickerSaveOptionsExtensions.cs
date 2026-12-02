using Avalonia.Platform.Storage;

namespace Gamebook.Desktop.Tests;

public static class FilePickerSaveOptionsExtensions
{
    public static FilePickerSaveOptionsAssertions Should(this FilePickerSaveOptions instance) =>
        new(instance);
}
