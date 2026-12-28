using System.Text.RegularExpressions;

namespace Platform.Repository.Tests;

internal static partial class DocumentLinks
{
    public static IReadOnlyList<string> FindBroken(string documentPath, string content)
    {
        var folder = Path.GetDirectoryName(documentPath)!;

        return
        [
            .. LinkPattern().Matches(content)
                .Select(match => match.Groups["target"].Value)
                .Where(target => !Uri.TryCreate(target, UriKind.Absolute, out _))
                .Where(target => !Resolves(folder, documentPath, content, target)),
        ];
    }

    private static bool Resolves(string folder, string documentPath, string content, string target)
    {
        var parts = target.Split('#', 2);
        var path = parts[0].Length == 0 ? documentPath : Path.GetFullPath(Path.Combine(folder, parts[0]));

        if (!File.Exists(path) && !Directory.Exists(path) && path != documentPath)
        {
            return false;
        }

        if (parts.Length == 1)
        {
            return true;
        }

        var text = path == documentPath ? content : File.ReadAllText(path);
        return HeadingPattern().Matches(text).Any(match => ToAnchor(match.Groups["title"].Value) == parts[1]);
    }

    private static string ToAnchor(string title) =>
        AnchorNoisePattern().Replace(title.Trim().ToLowerInvariant(), string.Empty).Replace(' ', '-');

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)\)")]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"^#{1,6}\s+(?<title>.+)$", RegexOptions.Multiline)]
    private static partial Regex HeadingPattern();

    [GeneratedRegex(@"[^\p{L}\p{N}\- ]")]
    private static partial Regex AnchorNoisePattern();
}
