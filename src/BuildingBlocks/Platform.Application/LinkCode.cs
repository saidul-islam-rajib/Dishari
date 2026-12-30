using System.Security.Cryptography;
using System.Text;

namespace Platform.Application;

public static class LinkCode
{
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
    private const int Length = 24;

    public static string Create() => RandomNumberGenerator.GetString(Letters, Length);

    public static byte[] Hash(string code) => SHA256.HashData(Encoding.UTF8.GetBytes(code));
}
