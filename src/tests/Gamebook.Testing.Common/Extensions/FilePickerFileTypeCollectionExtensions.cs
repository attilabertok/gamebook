using Avalonia.Platform.Storage;
using Gamebook.Testing.Common.CustomAssertions;

namespace Gamebook.Testing.Common;

public static class FilePickerFileTypeCollectionExtensions
{
    public static FilePickerFileTypeCollectionAssertions Should(this IEnumerable<FilePickerFileType> instance) =>
        new(instance);
}
