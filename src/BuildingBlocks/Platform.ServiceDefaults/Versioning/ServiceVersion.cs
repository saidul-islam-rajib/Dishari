using System.Reflection;

namespace Platform.ServiceDefaults.Versioning;

public sealed record ServiceVersion(string Service, string Version, string Commit, string Source)
{
    private const string SourceKey = "SourceTree";
    private const string Unknown = "unknown";

    public static ServiceVersion Read(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var parts = (assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? Unknown)
            .Split('+', 2);
        var source = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == SourceKey)?.Value;

        return new ServiceVersion(
            assembly.GetName().Name!,
            parts[0],
            parts.Length > 1 ? parts[1] : Unknown,
            string.IsNullOrEmpty(source) ? Unknown : source);
    }
}
