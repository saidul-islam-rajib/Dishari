namespace Platform.RuleChecker;

public sealed class CheckerCommand(
    GitRepository repository,
    Func<string, string?> readVariable,
    TextWriter output)
{
    public const int Passed = 0;
    public const int Failed = 1;
    public const int WrongUse = 2;

    private const string RulesPath = "config/rules.json";
    private static readonly char[] _wordSeparators = [',', '\n', ';'];

    public int Run(IReadOnlyList<string> arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var rules = RuleSet.Parse(File.ReadAllText(Path.Combine(repository.Root, RulesPath)));
        var bannedWords = ReadBannedWords(rules);

        if (bannedWords.Length == 0)
        {
            output.WriteLine($"No banned words are set in {rules.BannedWordsVariable} or git {rules.BannedWordsGitSetting}.");
        }

        var checker = new FileRules(rules, bannedWords);

        IEnumerable<Finding>? findings = arguments switch
        {
            ["all"] => repository.ReadTrackedFiles().SelectMany(checker.Check),
            ["staged"] => repository.ReadStagedFiles().SelectMany(checker.Check)
                .Concat(checker.CheckBranchName(repository.ReadBranchName())),
            ["message", var path] => checker.CheckCommitMessage("message", File.ReadAllText(path)),
            ["commits", var range] => repository.ReadCommitMessages(range)
                .SelectMany(entry => checker.CheckCommitMessage(entry.Commit, entry.Message)),
            _ => null,
        };

        return findings is null ? ExplainUse() : Report([.. findings]);
    }

    private string[] ReadBannedWords(RuleSet rules) =>
        (readVariable(rules.BannedWordsVariable) ?? repository.ReadSetting(rules.BannedWordsGitSetting) ?? string.Empty)
            .Split(_wordSeparators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private int Report(IReadOnlyList<Finding> findings)
    {
        foreach (var finding in findings)
        {
            output.WriteLine($"{finding.Path}:{finding.Line}: {finding.Rule}");
        }

        output.WriteLine($"Rule breaks: {findings.Count}");
        return findings.Count == 0 ? Passed : Failed;
    }

    private int ExplainUse()
    {
        output.WriteLine("Use: all | staged | message <file> | commits <range>");
        return WrongUse;
    }
}
