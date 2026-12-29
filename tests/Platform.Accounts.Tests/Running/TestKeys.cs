using System.Security.Cryptography;
using Platform.Persistence;

namespace Platform.Accounts.Tests.Running;

internal static class TestKeys
{
    public static string OwnerSetupCode { get; } = Create();

    public static string Content { get; } = Create();

    public static string Index { get; } = Create();

    public static string Signing { get; } = CreateSigning(ECCurve.NamedCurves.nistP256);

    public static string Encryption { get; } = Create();

    public static string CreateSigning(ECCurve curve)
    {
        using var key = ECDsa.Create(curve);
        return Convert.ToBase64String(key.ExportPkcs8PrivateKey());
    }

    public static string Create(int bytes = PersonalDataOptions.KeyBytes) =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));
}
