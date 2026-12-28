namespace Platform.RuleChecker.Tests;

public sealed class CheckerCommandTests : IDisposable
{
    private readonly TemporaryRepository _repository = new();

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void Clean_files_pass()
    {
        _repository.Write("a.cs", "class A;");

        _repository.Check(SampleRules.BannedWord, "all").ExitCode.ShouldBe(CheckerCommand.Passed);
    }

    [Fact]
    public void A_new_file_that_is_not_tracked_yet_is_checked()
    {
        _repository.Write("a.cs", "class A; // note");

        var (exitCode, output) = _repository.Check(SampleRules.BannedWord, "all");

        exitCode.ShouldBe(CheckerCommand.Failed);
        output.ShouldContain("a.cs:1: comment");
    }

    [Fact]
    public void Only_the_staged_content_is_checked_before_a_commit()
    {
        _repository.Write("a.cs", "class A; // note");
        _repository.Git("add", "a.cs");
        _repository.Write("a.cs", "class A;");
        _repository.Write("b.cs", "class B; // note");

        var (exitCode, output) = _repository.Check(SampleRules.BannedWord, "staged");

        exitCode.ShouldBe(CheckerCommand.Failed);
        output.ShouldContain("a.cs:1: comment");
        output.ShouldNotContain("b.cs");
    }

    [Fact]
    public void A_deleted_or_binary_file_is_skipped()
    {
        _repository.Write("a.cs", "class A; // note");
        _repository.Write("b.cs", "\0 // note");
        _repository.Git("add", ".");
        _repository.Git("commit", "--quiet", "--message", "Add");
        File.Delete(Path.Combine(_repository.Folder, "a.cs"));

        _repository.Check(SampleRules.BannedWord, "all").ExitCode.ShouldBe(CheckerCommand.Passed);
    }

    [Fact]
    public void A_branch_with_a_banned_word_is_refused_before_a_commit()
    {
        _repository.Git("switch", "--quiet", "--create", $"{SampleRules.BannedWord}/work");

        _repository.Check(SampleRules.BannedWord, "staged").ExitCode.ShouldBe(CheckerCommand.Failed);
    }

    [Fact]
    public void Commit_messages_in_a_range_are_checked()
    {
        _repository.Git("commit", "--quiet", "--allow-empty", "--message", $"Add {SampleRules.BannedWord}");
        _repository.Git("commit", "--quiet", "--allow-empty", "--message", "Add a page");

        _repository.Check(SampleRules.BannedWord, "commits", "HEAD~2..HEAD").ExitCode.ShouldBe(CheckerCommand.Failed);
        _repository.Check(SampleRules.BannedWord, "commits", "HEAD~1..HEAD").ExitCode.ShouldBe(CheckerCommand.Passed);
    }

    [Fact]
    public void A_commit_message_file_is_checked()
    {
        _repository.Write("message.txt", "Co-authored-by: Someone");

        _repository.Check(null, "message", Path.Combine(_repository.Folder, "message.txt")).ExitCode
            .ShouldBe(CheckerCommand.Failed);
    }

    [Fact]
    public void Banned_words_can_come_from_the_git_settings()
    {
        _repository.Git("config", "platform.bannedwords", $"other, {SampleRules.BannedWord}");
        _repository.Write("a.md", SampleRules.BannedWord);

        _repository.Check(null, "all").ExitCode.ShouldBe(CheckerCommand.Failed);
    }

    [Fact]
    public void Missing_banned_words_are_reported_and_the_other_rules_still_work()
    {
        _repository.Write("a.cs", "class A; // note");

        var (exitCode, output) = _repository.Check(null, "all");

        exitCode.ShouldBe(CheckerCommand.Failed);
        output.ShouldContain("No banned words are set");
    }

    [Theory]
    [InlineData]
    [InlineData("unknown")]
    [InlineData("message")]
    public void Wrong_use_is_explained(params string[] arguments)
    {
        _repository.Check(null, arguments).ExitCode.ShouldBe(CheckerCommand.WrongUse);
    }

    [Fact]
    public void An_unknown_commit_range_is_an_error()
    {
        Should.Throw<InvalidOperationException>(() => _repository.Check(null, "commits", "missing..HEAD"));
    }
}
