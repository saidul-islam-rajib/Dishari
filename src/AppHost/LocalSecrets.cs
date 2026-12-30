using System.Security.Cryptography;
using Aspire.Hosting.Dotnet;

namespace Platform.AppHost;

internal static class LocalSecrets
{
    private const int KeyBytes = 32;
    private const string KeyName = "local";

    public static IResourceBuilder<DotnetProjectResource> WithNewSecrets(
        this IResourceBuilder<DotnetProjectResource> service, string ownerSetupCode) => service
            .WithNewDataKeys()
            .WithEnvironment("Tokens__SigningKeys__0", CreateSigningKey())
            .WithEnvironment("Staff__OwnerSetupCode", ownerSetupCode.Length > 0 ? ownerSetupCode : CreateKey())
            .WithEnvironment("Tokens__EncryptionKeys__0", CreateKey());

    public static IResourceBuilder<DotnetProjectResource> WithNewDataKeys(
        this IResourceBuilder<DotnetProjectResource> service) => service
            .WithEnvironment("PersonalData__CurrentKey", KeyName)
            .WithEnvironment($"PersonalData__Keys__{KeyName}", CreateKey())
            .WithEnvironment("PersonalData__IndexKey", CreateKey());

    public static string CreatePassword() => RandomNumberGenerator.GetHexString(KeyBytes);

    private static string CreateKey() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));

    private static string CreateSigningKey()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return Convert.ToBase64String(key.ExportPkcs8PrivateKey());
    }
}
