using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Platform.Application;

namespace Platform.Architecture.Tests;

public sealed class AuditTextTests
{
    private const string Prefix = "audit.";

    [Fact]
    public void Every_recorded_action_has_a_text()
    {
        var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine(SourceProjects.Root, "config", "languages", "en.json")))!;
        var actions = SourceProjects.Files.Keys
            .Select(Assembly.Load)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.IsClass && !type.IsAbstract && type.IsAssignableTo(typeof(IAudited)))
            .SelectMany(type => new[] { ReadAction(type, answer: true), ReadAction(type, answer: false) })
            .Distinct()
            .ToArray();

        actions.ShouldNotBeEmpty();
        actions.Where(action => !texts.ContainsKey(Prefix + action)).ShouldBeEmpty();
    }

    private static string ReadAction(Type type, bool answer)
    {
        var request = RuntimeHelpers.GetUninitializedObject(type);

        foreach (var property in type.GetProperties().Where(property => property.PropertyType == typeof(bool) && property.CanWrite))
        {
            property.SetValue(request, answer);
        }

        return ((IAudited)request).Audit.Action;
    }
}
