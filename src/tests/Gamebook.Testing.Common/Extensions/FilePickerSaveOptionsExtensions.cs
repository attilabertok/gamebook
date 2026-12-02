using Avalonia.Platform.Storage;
using Gamebook.Testing.Common.CustomAssertions;

namespace Gamebook.Testing.Common;

public static class FilePickerSaveOptionsExtensions
{
    public static FilePickerSaveOptionsAssertions Should(this FilePickerSaveOptions instance) =>
        new(instance);
}
