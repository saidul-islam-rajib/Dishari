using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace Platform.ServiceDefaults.Configuration;

internal static class SharedConfiguration
{
    private const string ResourceName = "service-defaults.json";

    public static void AddFirst(IConfigurationManager configuration)
    {
        using var stream = typeof(SharedConfiguration).Assembly.GetManifestResourceStream(ResourceName)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        configuration.Sources.Insert(0, new JsonStreamConfigurationSource { Stream = new MemoryStream(copy.ToArray()) });
    }
}
