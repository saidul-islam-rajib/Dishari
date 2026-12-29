using System.Reflection;
using System.Text.Json;

namespace Platform.Dangers.Catalog;

public static class CatalogFiles
{
    public const string HoleMap = "hole-map.json";
    public const string DangerTypes = "danger-types.json";
    public const string WarningWording = "warning-wording.json";

    public static T Read<T>(string resource) => Read<T>(typeof(CatalogFiles).Assembly, resource);

    public static T Read<T>(Assembly assembly, string resource)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        using var stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The file {resource} is missing.");
        return JsonSerializer.Deserialize<T>(stream, JsonSerializerOptions.Web)!;
    }
}
