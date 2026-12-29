using System.Net.Http.Json;
using System.Reflection;

namespace Platform.AppHost;

public sealed class SourceCheck(HttpClient client, string expected)
{
    private const string SourceKey = "SourceTree";
    private const string VersionPath = "/version";

    public static string ReadOwnSource() => typeof(SourceCheck).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == SourceKey)
        .Value!;

    public async Task<string?> FindProblemAsync(string name, Uri address, CancellationToken cancellationToken)
    {
        var running = await client.GetFromJsonAsync<RunningVersion>(new Uri(address, VersionPath), cancellationToken);

        return running?.Source == expected
            ? null
            : $"{name} runs {running?.Source}, but the latest code is {expected}. Stop the old copy and start again.";
    }

    private sealed record RunningVersion(string Source);
}
