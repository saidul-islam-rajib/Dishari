using System.Text.Json;

namespace Platform.Live.Infrastructure;

public static class HoleMapFiles
{
    public static T Read<T>(string resource)
    {
        using var stream = typeof(HoleMapFiles).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The file {resource} is missing.");
        return JsonSerializer.Deserialize<T>(stream, JsonSerializerOptions.Web)!;
    }
}
