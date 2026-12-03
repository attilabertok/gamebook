using Avalonia.Platform.Storage;

namespace Gamebook.Desktop.Testing.Common;

public static class FilePickerFileTypeCollectionExtensions
{
    public static FilePickerFileTypeCollectionAssertions Should(this IEnumerable<FilePickerFileType> instance) =>
        new(instance);
}
