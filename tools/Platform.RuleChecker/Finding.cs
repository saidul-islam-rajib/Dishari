namespace Platform.RuleChecker;

public static class RuleNames
{
    public const string Comment = "comment";
    public const string Unfinished = "unfinished";
    public const string BannedWord = "banned-word";
    public const string Secret = "secret";
    public const string Address = "address";
    public const string CommitMessage = "commit-message";
}

public sealed record Finding(string Path, int Line, string Rule);

public sealed record SourceFile(string Path, string Content);
