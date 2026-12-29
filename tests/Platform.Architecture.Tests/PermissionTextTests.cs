using System.Reflection;
using System.Text.Json;
using Platform.Application;

namespace Platform.Architecture.Tests;

public sealed class PermissionTextTests
{
    [Fact]
    public void Every_permission_has_a_text_and_belongs_to_one_service()
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(SourceProjects.Root, "config", "languages", "en.json")))!;
        var permissions = SourceProjects.Files.Keys
            .Select(Assembly.Load)
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type.Name == "Permissions")
            .SelectMany(PermissionNames.ReadFrom)
            .ToArray();

        permissions.Length.ShouldBeGreaterThan(1);
        permissions.ShouldBeUnique();
        permissions.Where(permission => !texts.ContainsKey($"permission.{permission}")).ShouldBeEmpty();
    }
}
