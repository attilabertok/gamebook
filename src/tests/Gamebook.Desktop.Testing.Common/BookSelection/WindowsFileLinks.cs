using System.Runtime.InteropServices;
using FluentAssertions;

namespace Gamebook.Desktop.Testing.Common.BookSelection;

internal static class WindowsFileLinks
{
    public static void CreateHardLink(string alias, string path)
    {
        const int InvalidFunction = 1;
        const int NotSupported = 50;
        var created = TestNativeMethods.CreateHardLink(alias, path, IntPtr.Zero);
        var error = Marshal.GetLastPInvokeError();
        var unsupported = error is InvalidFunction or NotSupported;
        Assert.SkipWhen(created == 0 && unsupported, "The test output volume does not support hard links.");
        created.Should().NotBe(0, "the test hard link is required (Win32 error {0})", error);
    }

    private static class TestNativeMethods
    {
        [DllImport("kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        public static extern int CreateHardLink(string path, string existingPath, IntPtr securityAttributes);
    }
}
