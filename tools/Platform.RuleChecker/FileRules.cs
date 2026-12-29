using System.Text.RegularExpressions;
using Microsoft.Extensions.FileSystemGlobbing;

namespace Platform.RuleChecker;

public sealed class FileRules
{
    private static readonly TimeSpan _patternTimeout = TimeSpan.FromSeconds(5);
    private readonly IReadOnlyList<(LanguageRule Language, Matcher Files)> _languages;
    private readonly IReadOnlyList<(AcceptedCase Exception, Matcher Files)> _exceptions;
    private readonly IReadOnlyList<Regex> _unfinished;
    private readonly IReadOnlyList<Regex> _secrets;
    private readonly IReadOnlyList<Regex> _addresses;
    private readonly IReadOnlyList<Regex> _allowedAddresses;
    private readonly IReadOnlyList<Regex> _commitMessages;
    private readonly IReadOnlyList<Regex> _bannedWords;

    public FileRules(RuleSet rules, IEnumerable<string> bannedWords)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _languages = [.. rules.Languages.Select(language => (language, ToMatcher(language.Files)))];
        _exceptions = [.. rules.Exceptions.Select(exception => (exception, ToMatcher(exception.Files)))];
        _unfinished = ToPatterns(rules.UnfinishedMarkers);
        _secrets = ToPatterns(rules.Secrets);
        _addresses = ToPatterns(rules.FixedAddresses);
        _allowedAddresses = ToPatterns(rules.AllowedAddresses);
        _commitMessages = ToPatterns(rules.CommitMessages);
        _bannedWords = ToPatterns(bannedWords.Select(word => $"(?i){Regex.Escape(word)}"));
    }

    public IReadOnlyList<Finding> Check(SourceFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        var language = _languages.FirstOrDefault(candidate => candidate.Files.Match(file.Path).HasMatches).Language;
        var findings = new List<Finding>();

        if (_bannedWords.Any(pattern => pattern.IsMatch(file.Path)))
        {
            findings.Add(new Finding(file.Path, 0, RuleNames.BannedWord));
        }

        var scanned = Scan(file, language);
        findings.AddRange(scanned.CommentLines.Select(line => new Finding(file.Path, line, RuleNames.Comment)));
        findings.AddRange(Find(file.Path, scanned.TextWithoutStrings, _unfinished, RuleNames.Unfinished));
        findings.AddRange(Find(file.Path, file.Content, _bannedWords, RuleNames.BannedWord));
        findings.AddRange(Find(file.Path, file.Content, _secrets, RuleNames.Secret));

        if (language?.Code == true)
        {
            findings.AddRange(Find(file.Path, file.Content, _addresses, RuleNames.Address, _allowedAddresses));
        }

        return [.. findings.Where(finding => !IsExcepted(finding)).Distinct()];
    }

    public IReadOnlyList<Finding> CheckCommitMessage(string source, string message) =>
    [
        .. Find(source, message, _commitMessages, RuleNames.CommitMessage),
        .. Find(source, message, _bannedWords, RuleNames.BannedWord),
    ];

    public IReadOnlyList<Finding> CheckBranchName(string branch) =>
        Find(branch, branch, _bannedWords, RuleNames.BannedWord);

    private static ScannedText Scan(SourceFile file, LanguageRule? language) => language switch
    {
        null => new ScannedText([], file.Content),
        { Name: "csharp" } => CSharpScanner.Scan(file.Content),
        _ => DelimiterScanner.Scan(file.Content, language),
    };

    private static Finding[] Find(
        string path,
        string text,
        IReadOnlyList<Regex> patterns,
        string rule,
        IReadOnlyList<Regex>? allowed = null) =>
    [
        .. patterns
            .SelectMany(pattern => pattern.Matches(text))
            .Where(match => allowed?.Any(pattern => pattern.IsMatch(match.Value)) != true)
            .Select(match => new Finding(path, TextMask.LineAt(text, match.Index), rule)),
    ];

    private bool IsExcepted(Finding finding) => _exceptions.Any(candidate =>
        candidate.Exception.Rules.Contains(finding.Rule) && candidate.Files.Match(finding.Path).HasMatches);

    private static Matcher ToMatcher(IReadOnlyList<string> files)
    {
        var matcher = new Matcher(StringComparison.Ordinal);
        matcher.AddIncludePatterns(files);
        return matcher;
    }

    private static Regex[] ToPatterns(IEnumerable<string> patterns) =>
        [.. patterns.Select(pattern => new Regex(pattern, RegexOptions.CultureInvariant | RegexOptions.Multiline, _patternTimeout))];
}
