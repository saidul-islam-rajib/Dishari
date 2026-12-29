using System.Text.RegularExpressions;

namespace Platform.Repository.Tests;

internal sealed record DesignRule(string Name, string Pattern)
{
    public IEnumerable<string> FindBreaks(string content) =>
        Regex.Matches(content, Pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(10))
            .Select(match => $"{Name} in line {content.AsSpan(0, match.Index).Count('\n') + 1}: {match.Value.Trim()}");
}

internal static class DesignRules
{
    private const string PhoneParts =
        "Text|Words|Help|Strong|News|Wrong|Headline|PageTitle|GroupTitle|Group|Notice|Badge|ActionButton|ListRow|SwitchRow|Entry|Question|Action";

    public static IReadOnlyList<DesignRule> DashboardScreen { get; } =
    [
        new("Own style", @"\b(?:className|style)=(?:""|\{)"),
        new("Fixed colour", @"#[0-9a-fA-F]{3,8}\b(?=[""'`;\s])|\b(?:rgba?|hsla?)\("),
        new("Fixed text", @"(?<=[\w""}/]\s*)>\s*[A-Za-z][^<>{}=;()]*</"),
        new("Fixed name", @"\b(?:aria-label|placeholder|alt)=""[^""]*[A-Za-z][^""]*"""),
    ];

    public static IReadOnlyList<DesignRule> StyleSheet { get; } =
    [
        new("Fixed colour", @"#[0-9a-fA-F]{3,8}\s*[;)]|\b(?:rgba?|hsla?)\("),
        new("Fixed letter", @"font-family:(?!\s*(?:var\(|inherit))[^;]+"),
        new("Fixed size", @"font-size:(?!\s*(?:var\(|inherit|100%))[^;]+"),
        new("Fixed space", @"(?:gap|padding[a-z-]*|margin[a-z-]*):[^;]*\d(?:px|rem|em)\b"),
    ];

    public static IReadOnlyList<DesignRule> PhoneScreen { get; } =
    [
        new("Fixed size", @"\b\d+(?:\.\d+)?f?\.(?:dp|sp)\b"),
        new("Fixed colour", @"\bColor\(|\bColor\.[A-Z]\w+"),
        new("Own style", @"\bMaterialTheme\b|\bfontSize\b|\bFontWeight\b|\bFontFamily\b"),
        new("Unshared part", @"import androidx\.compose\.material3\.(?!Surface\b|Scaffold\b|LocalContentColor\b)\w+"),
        new("Fixed text", $@"\b(?:{PhoneParts})\(\s*""[^""]*[A-Za-z]"),
        new("Fixed name", @"\bcontentDescription\s*=\s*""[^""]*[A-Za-z]"),
    ];
}
