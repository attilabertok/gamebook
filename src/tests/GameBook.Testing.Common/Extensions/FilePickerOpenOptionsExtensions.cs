using Avalonia.Platform.Storage;
using GameBook.Testing.Common.CustomAssertions;

namespace GameBook.Testing.Common;

public static class FilePickerOpenOptionsExtensions
{
    public static FilePickerOpenOptionsAssertions Should(this FilePickerOpenOptions instance) =>
        new(instance);
}
