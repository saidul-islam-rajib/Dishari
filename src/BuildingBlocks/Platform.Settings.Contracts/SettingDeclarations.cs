using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Platform.Settings.Contracts;

public static class SettingDeclarations
{
    public const string ResourceName = "settings.json";
    public const string SharedPrefix = "settings/";
    public const string SharedSuffix = ".json";

    private static readonly JsonSerializerOptions _format = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static IReadOnlyList<DeclaredSetting> ReadFrom(Assembly service, string resource = ResourceName)
    {
        ArgumentNullException.ThrowIfNull(service);
        using var stream = service.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"{service.GetName().Name} has no {resource}.");
        return JsonSerializer.Deserialize<IReadOnlyList<DeclaredSetting>>(stream, _format)!;
    }

    public static IReadOnlyDictionary<string, IReadOnlyList<DeclaredSetting>> ReadSharedFrom(Assembly service)
    {
        ArgumentNullException.ThrowIfNull(service);
        return service.GetManifestResourceNames()
            .Where(name => name.StartsWith(SharedPrefix, StringComparison.Ordinal))
            .ToDictionary(name => name[SharedPrefix.Length..^SharedSuffix.Length], name => ReadFrom(service, name));
    }
}
