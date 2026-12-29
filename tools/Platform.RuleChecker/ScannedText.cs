namespace Platform.RuleChecker;

public sealed record ScannedText(IReadOnlyList<int> CommentLines, string TextWithoutStrings);
