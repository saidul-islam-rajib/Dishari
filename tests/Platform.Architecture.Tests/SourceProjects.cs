using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

namespace Platform.Architecture.Tests;

internal static class SourceProjects
{
    public static string Root { get; } = typeof(SourceProjects).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == "RepositoryRoot")
        .Value!;

    public static IReadOnlyDictionary<string, string> Files { get; } = Directory
        .EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
        .Where(path => !path.Contains("AppHost", StringComparison.Ordinal))
        .ToDictionary(path => Path.GetFileNameWithoutExtension(path)!);

    public static IReadOnlyList<string> ReadReferences(string project) =>
        [.. ReadDeclared(Files[project]), .. ReadCompiled(Path.Combine(AppContext.BaseDirectory, $"{project}.dll"))];

    private static IEnumerable<string> ReadDeclared(string projectFile) => XDocument.Load(projectFile)
        .Descendants()
        .Where(element => element.Name.LocalName is "ProjectReference" or "PackageReference" or "FrameworkReference")
        .Select(element => element.Attribute("Include")!.Value)
        .Select(value => value.EndsWith(".csproj", StringComparison.Ordinal) ? Path.GetFileNameWithoutExtension(value) : value);

    private static IReadOnlyList<string> ReadCompiled(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var file = new PEReader(stream);
        var metadata = file.GetMetadataReader();

        return
        [
            .. metadata.AssemblyReferences
                .Select(handle => metadata.GetString(metadata.GetAssemblyReference(handle).Name)),
        ];
    }
}
