using System.Security.Cryptography;
using Aspire.Hosting.Dotnet;

namespace Platform.AppHost;

internal static class PersonalDataKeys
{
    private const int KeyBytes = 32;
    private const string KeyName = "local";

    public static IResourceBuilder<DotnetProjectResource> WithNewPersonalDataKeys(
        this IResourceBuilder<DotnetProjectResource> service) => service
            .WithEnvironment("PersonalData__CurrentKey", KeyName)
            .WithEnvironment($"PersonalData__Keys__{KeyName}", Create())
            .WithEnvironment("PersonalData__IndexKey", Create());

    private static string Create() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyBytes));
}
