using Avalonia.Platform.Storage;
using GameBook.Testing.Common.CustomAssertions;

namespace GameBook.Testing.Common;

public static class FilePickerSaveOptionsExtensions
{
    public static FilePickerSaveOptionsAssertions Should(this FilePickerSaveOptions instance) =>
        new(instance);
}
