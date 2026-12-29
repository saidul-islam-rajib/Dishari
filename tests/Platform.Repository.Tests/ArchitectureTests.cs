using System.Text.RegularExpressions;

namespace Platform.Repository.Tests;

public sealed partial class ArchitectureTests
{
    private static string Source { get; } = Path.Combine(RepositoryFiles.Root, "src");

    [Fact]
    public void Every_service_is_described() =>
        FindMissing(
            Directory.EnumerateDirectories(Path.Combine(Source, "Services")).Select(folder => Path.GetFileName(folder)!),
            ReadDocument("architecture.md")).ShouldBeEmpty();

    [Fact]
    public void Every_message_is_listed()
    {
        var messages = Directory.EnumerateFiles(Source, "*.cs", SearchOption.AllDirectories)
            .Where(path => EventFilePattern().IsMatch(path.Replace('\\', '/')))
            .SelectMany(path => FindEvents(File.ReadAllText(path)))
            .ToArray();

        messages.ShouldNotBeEmpty();
        FindMissing(messages, ReadDocument("architecture", "messages.md")).ShouldBeEmpty();
    }

    [Fact]
    public void Every_table_is_shown()
    {
        var tables = Directory.EnumerateFiles(Source, "*ModelSnapshot.cs", SearchOption.AllDirectories)
            .SelectMany(path => FindTables(File.ReadAllText(path)))
            .ToArray();

        tables.ShouldNotBeEmpty();
        FindMissing(tables, ReadDocument("architecture", "data.md")).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("", "reports", new[] { "reports" })]
    [InlineData("old_reports reports_old", "reports", new[] { "reports" })]
    [InlineData("the `reports` table", "reports", new string[0])]
    [InlineData("reports", "Reports", new[] { "Reports" })]
    public void Only_the_whole_name_counts(string document, string name, string[] expected) =>
        FindMissing([name], document).ShouldBe(expected);

    [Theory]
    [InlineData("public sealed record Sent(Guid Id);", new[] { "Sent" })]
    [InlineData("public sealed record HeldRole(bool All);\npublic sealed record Changed(IReadOnlyList<HeldRole> Roles);", new[] { "Changed" })]
    [InlineData("public sealed record Details\n{\n}", new string[0])]
    [InlineData("", new string[0])]
    public void Parts_of_a_message_are_not_messages(string content, string[] expected) =>
        FindEvents(content).ShouldBe(expected);

    [Theory]
    [InlineData("b.ToTable(\"reports\");", new[] { "reports" })]
    [InlineData("b.ToTable(\"known_rights\", (string)null);", new[] { "known_rights" })]
    [InlineData("b.HasKey(\"Id\");", new string[0])]
    public void Tables_are_read_in_every_form(string content, string[] expected) =>
        FindTables(content).ShouldBe(expected);

    private static string ReadDocument(params string[] path) =>
        File.ReadAllText(Path.Combine([RepositoryFiles.Root, "docs", .. path]));

    private static string[] FindMissing(IEnumerable<string> names, string document) =>
        [.. names.Distinct().Where(name => !Regex.IsMatch(document, $@"\b{Regex.Escape(name)}\b"))];

    private static string[] FindEvents(string content)
    {
        var records = RecordPattern().Matches(content).Select(match => match.Groups["name"].Value);
        return [.. records.Where(name => !Regex.IsMatch(content, $@"(<{name}>|\b{name}\??\s+[A-Z])"))];
    }

    private static string[] FindTables(string content) =>
        [.. TablePattern().Matches(content).Select(match => match.Groups["name"].Value)];

    [GeneratedRegex(@"\.Contracts/Events/[^/]+\.cs$")]
    private static partial Regex EventFilePattern();

    [GeneratedRegex(@"record (?<name>\w+)\(")]
    private static partial Regex RecordPattern();

    [GeneratedRegex(@"ToTable\(""(?<name>\w+)""")]
    private static partial Regex TablePattern();
}
