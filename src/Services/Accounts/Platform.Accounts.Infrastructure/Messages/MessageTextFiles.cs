using System.Reflection;
using System.Text.Json;
using Platform.Accounts.Application.Messages;

namespace Platform.Accounts.Infrastructure.Messages;

public sealed class MessageTextFiles : IMessageTexts, IBrand
{
    public const string DefaultLanguage = "en";

    private const string BrandingFile = "branding.json";
    private const string LanguagePrefix = "languages.";
    private const string NameValue = "name";

    private static readonly Assembly _assembly = typeof(MessageTextFiles).Assembly;

    private readonly Dictionary<string, Dictionary<string, string>> _languages = _assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith(LanguagePrefix, StringComparison.Ordinal))
        .ToDictionary(name => name[LanguagePrefix.Length..].Split('.')[0], Read);

    public string Name { get; } = Read(BrandingFile)[NameValue];

    public string Write(string language, string key, params IEnumerable<(string Name, string Value)> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var texts = _languages.GetValueOrDefault(language) ?? _languages[DefaultLanguage];

        return values.Append((NameValue, Name)).Aggregate(
            texts[key],
            (text, value) => text.Replace($"{{{value.Item1}}}", value.Item2, StringComparison.Ordinal));
    }

    private static Dictionary<string, string> Read(string resource)
    {
        using var stream = _assembly.GetManifestResourceStream(resource)!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }
}
