using System.Reflection;

namespace Platform.RuleChecker.Tests;

internal static class SampleRules
{
    public const string BannedWord = "forbiddenbrand";

    public static string RulesJson { get; } = File.ReadAllText(Path.Combine(
        typeof(SampleRules).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "RepositoryRoot")
            .Value!,
        "config",
        "rules.json"));

    public static FileRules Create() => new(RuleSet.Parse(RulesJson), [BannedWord]);
}
