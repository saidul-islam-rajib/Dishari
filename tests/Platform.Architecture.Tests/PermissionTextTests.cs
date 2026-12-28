using System.Reflection;
using System.Text.Json;

namespace Platform.Architecture.Tests;

public sealed class PermissionTextTests
{
    private const string Prefix = "permission.";

    [Fact]
    public void Every_permission_has_a_text_and_every_text_a_permission()
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(SourceProjects.Root, "config", "languages", "en.json")))!;
        var permissions = SourceProjects.Files.Keys
            .Select(Assembly.Load)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.Name == "Permissions")
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Select(field => $"{Prefix}{field.GetRawConstantValue()}");

        texts.Keys.Where(key => key.StartsWith(Prefix, StringComparison.Ordinal)).ShouldBe(permissions, ignoreOrder: true);
    }
}
