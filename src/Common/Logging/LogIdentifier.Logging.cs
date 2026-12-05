using System.Security.Cryptography;
using System.Text;

namespace GameBook.Common.Logging;

public static class LogIdentifier
{
    public static string Fingerprint(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..16];
}
