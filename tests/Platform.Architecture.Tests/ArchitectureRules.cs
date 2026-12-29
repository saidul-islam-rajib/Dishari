using System.Text.Json;

namespace Platform.Architecture.Tests;

internal sealed record LayerRule(string Layer, IReadOnlyList<string>? Allowed = null, IReadOnlyList<string>? Forbidden = null);

internal sealed record ArchitectureRules(
    string ProjectPrefix,
    IReadOnlyList<string> SharedProjects,
    IReadOnlyList<string> SharedLayers,
    IReadOnlyList<LayerRule> Layers)
{
    public static ArchitectureRules Load() => JsonSerializer.Deserialize<ArchitectureRules>(
        File.ReadAllText(Path.Combine(SourceProjects.Root, "config", "architecture.json")),
        JsonSerializerOptions.Web)!;

    public IReadOnlyList<string> FindBroken(string project, IEnumerable<string> references)
    {
        var rule = Layers.FirstOrDefault(candidate => candidate.Layer == LayerOf(project));

        return
        [
            .. references
                .Where(reference => reference != project)
                .Where(reference => IsRefusedByLayer(rule, reference) || BelongsToAnotherService(project, reference))
                .Distinct(),
        ];
    }

    public bool Covers(string project) =>
        SharedProjects.Contains(project) || Layers.Any(rule => rule.Layer == LayerOf(project));

    private static bool IsRefusedByLayer(LayerRule? rule, string reference) =>
        rule?.Allowed?.Any(pattern => Matches(pattern, reference)) == false
        || rule?.Forbidden?.Any(pattern => Matches(pattern, reference)) == true;

    private static bool Matches(string pattern, string reference) => pattern.StartsWith('*')
        ? reference.EndsWith(pattern[1..], StringComparison.Ordinal) && reference.Count(character => character == '.') > 1
        : reference == pattern || reference.StartsWith($"{pattern}.", StringComparison.Ordinal);

    private static string LayerOf(string project) => project.Split('.')[^1];

    private bool BelongsToAnotherService(string project, string reference) =>
        reference.StartsWith(ProjectPrefix, StringComparison.Ordinal)
        && !SharedProjects.Contains(reference)
        && !SharedLayers.Contains(LayerOf(reference))
        && ServiceOf(reference) != ServiceOf(project);

    private string ServiceOf(string project) => project[ProjectPrefix.Length..].Split('.')[0];
}
