using System.Globalization;
using System.Text.RegularExpressions;

namespace Platform.Repository.Tests;

internal static partial class RequirementNumbers
{
    public static IReadOnlySet<int> FindDefined(IEnumerable<string> contents) =>
        contents
            .SelectMany(content => DefinitionPattern().Matches(content))
            .Select(match => ToNumber(match.Groups["number"].Value))
            .ToHashSet();

    public static IReadOnlySet<int> FindMentioned(string content) =>
        MentionPattern().Matches(content)
            .SelectMany(Expand)
            .ToHashSet();

    private static IEnumerable<int> Expand(Match match)
    {
        var numbers = NumberPattern().Matches(match.Value).Select(number => ToNumber(number.Value)).ToArray();

        return match.Value.Contains(" to ", StringComparison.Ordinal)
            ? Enumerable.Range(numbers[0], numbers[^1] - numbers[0] + 1)
            : numbers;
    }

    private static int ToNumber(string value) => int.Parse(value, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"^## REQ-(?<number>\d+):", RegexOptions.Multiline)]
    private static partial Regex DefinitionPattern();

    [GeneratedRegex(@"REQ-\d+(?: to \d+|(?:, \d{3})*)")]
    private static partial Regex MentionPattern();

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberPattern();
}
