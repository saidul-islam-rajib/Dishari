using System.Text.RegularExpressions;

namespace Platform.ServiceDefaults.Logging;

public sealed class PrivateText
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(1);
    private readonly Regex[] _patterns;
    private readonly string _replacement;

    public PrivateText(PrivacyOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _replacement = options.Replacement;
        _patterns =
        [
            .. options.Patterns.Select(pattern =>
                new Regex(pattern, RegexOptions.Compiled | RegexOptions.CultureInvariant, _timeout)),
        ];
    }

    public string Hide(string text) =>
        _patterns.Aggregate(text, (current, pattern) => pattern.Replace(current, _replacement));
}
