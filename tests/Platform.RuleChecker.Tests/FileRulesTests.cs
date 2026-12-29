using System.Text.Json;

namespace Platform.RuleChecker.Tests;

public sealed class FileRulesTests
{
    private readonly FileRules _rules = SampleRules.Create();

    [Theory]
    [InlineData("a.cs", "class A; // note", 1)]
    [InlineData("a.cs", "class A\n{\n    /* note */\n}", 3)]
    [InlineData("a.cs", "/// <summary>note</summary>\nclass A;", 1)]
    [InlineData("a.cs", "#if NEVER\n#endif // note\nclass A;", 2)]
    [InlineData("a.ts", "const a = 1; // note", 1)]
    [InlineData("a.tsx", "<p>{/* note */}</p>", 1)]
    [InlineData("a.kt", "val a = \"x\" // note", 1)]
    [InlineData("a.kts", "/* never closed", 1)]
    [InlineData("a.json", "{\n  // note\n}", 2)]
    [InlineData("a.css", "/* note */ a { }", 1)]
    [InlineData("a.csproj", "<Project>\n<!-- note --></Project>", 2)]
    [InlineData("a.yml", "# note\nname: a", 1)]
    [InlineData("a.sh", "#!/bin/sh\necho 1 # note", 2)]
    [InlineData("deep/folder/Dockerfile", "# note", 1)]
    [InlineData(".gitignore", "bin/\n# note", 2)]
    [InlineData("a.sql", "select 1 -- note", 1)]
    public void A_comment_is_refused(string path, string content, int line)
    {
        _rules.Check(new SourceFile(path, content)).ShouldBe([new Finding(path, line, RuleNames.Comment)]);
    }

    [Theory]
    [InlineData("a.cs", "var a = \"// text\";")]
    [InlineData("a.cs", "var a = @\"/* text \"\" */\";")]
    [InlineData("a.cs", "var a = \"\"\"\n// text\n\"\"\";")]
    [InlineData("a.cs", "var a = $\"// {1} /* text */\";")]
    [InlineData("a.ts", "const a = '// text';")]
    [InlineData("a.ts", "const a = `line\n// text`;")]
    [InlineData("a.ts", "const a = \"a \\\" // text\";")]
    [InlineData("a.ts", "const a = /a:\\/\\/b/;")]
    [InlineData("a.kt", "val a = \"\"\"\n// text \" \n\"\"\"")]
    [InlineData("a.yml", "color: '#ffffff'")]
    [InlineData("a.yml", "path: a#b")]
    [InlineData("a.sh", "#!/bin/sh\necho $#")]
    [InlineData("a.md", "# Title\n<!-- kept -->")]
    [InlineData("a.cs", "")]
    public void Text_that_only_looks_like_a_comment_is_accepted(string path, string content)
    {
        _rules.Check(new SourceFile(path, content)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("a.md", "TODO later")]
    [InlineData("a.md", "FIXME")]
    [InlineData("a.cs", "class TODO;")]
    [InlineData("a.cs", "throw new NotImplementedException();")]
    public void Unfinished_work_is_refused(string path, string content)
    {
        _rules.Check(new SourceFile(path, content)).ShouldBe([new Finding(path, 1, RuleNames.Unfinished)]);
    }

    [Theory]
    [InlineData("a.cs", "var a = \"TODO\";")]
    [InlineData("a.md", "The todo list and TODOS")]
    public void Text_that_only_looks_unfinished_is_accepted(string path, string content)
    {
        _rules.Check(new SourceFile(path, content)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("a.md", "Made by ForbiddenBrand", 1)]
    [InlineData("a.cs", "\nvar a = \"forbiddenbrand\";", 2)]
    [InlineData("docs/forbiddenbrand.md", "Fine", 0)]
    [InlineData("noextension", "xFORBIDDENBRANDx", 1)]
    public void A_banned_word_is_refused_in_names_and_text(string path, string content, int line)
    {
        _rules.Check(new SourceFile(path, content)).ShouldBe([new Finding(path, line, RuleNames.BannedWord)]);
    }

    [Theory]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----")]
    [InlineData("AKIAABCDEFGHIJKLMNOP")]
    [InlineData("AIzaabcdefghijklmnopqrstuvwxyz012345678")]
    [InlineData("ghp_abcdefghijklmnopqrstuvwxyz0123456789")]
    [InlineData("Host=db;Password=correcthorsebattery;")]
    [InlineData("apikey: abcdefghijklmnop")]
    public void A_secret_is_refused(string content)
    {
        _rules.Check(new SourceFile("a.txt", content)).ShouldBe([new Finding("a.txt", 1, RuleNames.Secret)]);
    }

    [Theory]
    [InlineData("password: ${DATABASE_PASSWORD}")]
    [InlineData("Password=short;")]
    [InlineData("The password is kept outside the repository.")]
    public void Text_about_a_secret_is_accepted(string content)
    {
        _rules.Check(new SourceFile("a.txt", content)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("a.cs", "var a = \"https://example.com/path\";")]
    [InlineData("a.kt", "val a = \"10.0.0.1\"")]
    [InlineData("a.ts", "const a = 'ws://localhost:80';")]
    public void A_fixed_address_in_code_is_refused(string path, string content)
    {
        _rules.Check(new SourceFile(path, content)).ShouldBe([new Finding(path, 1, RuleNames.Address)]);
    }

    [Theory]
    [InlineData("a.json", "{ \"address\": \"https://example.com\" }")]
    [InlineData("a.md", "https://example.com")]
    [InlineData("a.kt", "val a = \"http://schemas.android.com/apk\"")]
    [InlineData("tests/Sample/a.cs", "var a = \"https://example.com\";")]
    public void An_address_outside_code_is_accepted(string path, string content)
    {
        _rules.Check(new SourceFile(path, content)).ShouldBeEmpty();
    }

    [Fact]
    public void A_listed_generated_file_may_hold_comments_but_not_banned_words()
    {
        _rules.Check(new SourceFile("web/admin/pnpm-lock.yaml", "# note\nname: forbiddenbrand"))
            .ShouldBe([new Finding("web/admin/pnpm-lock.yaml", 2, RuleNames.BannedWord)]);
    }

    [Fact]
    public void Every_rule_break_in_one_file_is_reported()
    {
        _rules.Check(new SourceFile("a.ts", "// one\nconst a = 'https://example.com'; // forbiddenbrand"))
            .Select(finding => (finding.Line, finding.Rule))
            .ShouldBe(
                [(1, RuleNames.Comment), (2, RuleNames.Comment), (2, RuleNames.BannedWord), (2, RuleNames.Address)],
                ignoreOrder: true);
    }

    [Theory]
    [InlineData("Add a page\n\nCo-Authored-By: Someone <a@b.c>", RuleNames.CommitMessage)]
    [InlineData("Add a page generated with a tool", RuleNames.CommitMessage)]
    [InlineData("Add forbiddenbrand", RuleNames.BannedWord)]
    public void A_commit_message_with_credit_is_refused(string message, string rule)
    {
        _rules.CheckCommitMessage("message", message).Select(finding => finding.Rule).ShouldBe([rule]);
    }

    [Fact]
    public void A_plain_commit_message_is_accepted()
    {
        _rules.CheckCommitMessage("message", "Add a page").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("feature/foundation", 0)]
    [InlineData("forbiddenbrand/foundation", 1)]
    [InlineData("", 0)]
    public void A_branch_name_is_checked(string branch, int expected)
    {
        _rules.CheckBranchName(branch).Count.ShouldBe(expected);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("{ \"unknown\": 1 }")]
    public void A_damaged_rule_list_is_refused(string json)
    {
        Should.Throw<JsonException>(() => RuleSet.Parse(json));
    }
}
