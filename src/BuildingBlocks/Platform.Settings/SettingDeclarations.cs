using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Platform.Settings.Contracts;

namespace Platform.Settings;

public static class SettingDeclarations
{
    private const string ResourceName = "settings.json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static IReadOnlyList<DeclaredSetting> ReadFrom(Assembly service)
    {
        ArgumentNullException.ThrowIfNull(service);
        using var stream = service.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"{service.GetName().Name} has no {ResourceName}.");
        return JsonSerializer.Deserialize<IReadOnlyList<DeclaredSetting>>(stream, _format)!;
    }
}
