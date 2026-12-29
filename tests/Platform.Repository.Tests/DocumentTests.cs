namespace Platform.Repository.Tests;

public sealed class DocumentTests
{
    public static TheoryData<string> Documents =>
        new(RepositoryFiles.Documents.Select(path => Path.GetRelativePath(RepositoryFiles.Root, path)));

    [Theory]
    [MemberData(nameof(Documents))]
    public void Every_link_leads_to_an_existing_place(string document)
    {
        var path = Path.Combine(RepositoryFiles.Root, document);

        DocumentLinks.FindBroken(path, File.ReadAllText(path)).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Documents))]
    public void Every_requirement_number_exists_or_is_kept_private(string document)
    {
        var requirements = Path.Combine(RepositoryFiles.Root, "docs", "requirements");
        var defined = RequirementNumbers.FindDefined(Directory.EnumerateFiles(requirements).Select(File.ReadAllText));
        var highest = defined.Max();
        var mentioned = RequirementNumbers.FindMentioned(File.ReadAllText(Path.Combine(RepositoryFiles.Root, document)));

        mentioned.Where(number => number < 1 || number > highest).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("[Missing](missing.md)", "missing.md")]
    [InlineData("[Missing part](#nowhere)", "#nowhere")]
    [InlineData("[Missing part](README.md#nowhere)", "README.md#nowhere")]
    public void A_broken_link_is_found(string content, string expected)
    {
        DocumentLinks.FindBroken(Path.Combine(RepositoryFiles.Root, "sample.md"), content).ShouldBe([expected]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("No links here")]
    [InlineData("[Site](https://team-sober.com/)")]
    [InlineData("[Licence](LICENSE)")]
    [InlineData("## Good, clear title\n[Same page](#good-clear-title)")]
    public void A_working_link_is_accepted(string content)
    {
        DocumentLinks.FindBroken(Path.Combine(RepositoryFiles.Root, "sample.md"), content).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("REQ-004", new[] { 4 })]
    [InlineData("REQ-001 to 003", new[] { 1, 2, 3 })]
    [InlineData("REQ-009, 015, 122", new[] { 9, 15, 122 })]
    [InlineData("REQ-009 and REQ-010", new[] { 9, 10 })]
    [InlineData("nothing", new int[0])]
    public void Requirement_numbers_are_read_from_every_form(string content, int[] expected)
    {
        RequirementNumbers.FindMentioned(content).ShouldBe(expected, ignoreOrder: true);
    }
}
