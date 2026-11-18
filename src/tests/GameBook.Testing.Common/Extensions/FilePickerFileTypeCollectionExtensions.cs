using Avalonia.Platform.Storage;
using GameBook.Testing.Common.CustomAssertions;

namespace GameBook.Testing.Common;

public static class FilePickerFileTypeCollectionExtensions
{
    public static FilePickerFileTypeCollectionAssertions Should(this IEnumerable<FilePickerFileType> instance) =>
        new(instance);
}
