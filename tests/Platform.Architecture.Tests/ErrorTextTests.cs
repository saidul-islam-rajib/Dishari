using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Platform.Architecture.Tests;

public sealed partial class ErrorTextTests
{
    private static readonly string _languages = Path.Combine(SourceProjects.Root, "config", "languages");

    public static TheoryData<string> Languages =>
        new(Directory.EnumerateFiles(_languages, "*.json").Select(path => Path.GetFileName(path)!));

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_error_code_has_a_text(string language)
    {
        var texts = Read(language);

        FindErrorCodes().Where(code => !texts.TryGetValue(code, out var text) || string.IsNullOrWhiteSpace(text))
            .ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void Every_language_has_the_same_texts_and_values(string language)
    {
        var expected = Read("en.json");
        var actual = Read(language);

        actual.Keys.ShouldBe(expected.Keys, ignoreOrder: true);
        actual.Where(text => !FindValues(text.Value).SetEquals(FindValues(expected[text.Key]))).ShouldBeEmpty();
    }

    [Theory]
    [MemberData(nameof(Languages))]
    public void No_text_is_written_twice(string language)
    {
        using var texts = JsonDocument.Parse(File.ReadAllText(Path.Combine(_languages, language)));

        texts.RootElement.EnumerateObject().Select(text => text.Name).ShouldBeUnique();
    }

    [Fact]
    public void Error_codes_are_unique()
    {
        var codes = FindErrorCodes();

        codes.ShouldNotBeEmpty();
        codes.ShouldBeUnique();
    }

    private static Dictionary<string, string> Read(string language) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(_languages, language)))!;

    private static string[] FindErrorCodes() =>
    [
        .. SourceProjects.Files.Keys
            .Select(Assembly.Load)
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.Name.EndsWith("ErrorCodes", StringComparison.Ordinal))
            .SelectMany(type => type.GetFields(BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy))
            .Where(field => field.IsLiteral)
            .Select(field => (string)field.GetRawConstantValue()!),
    ];

    private static HashSet<string> FindValues(string text) =>
        [.. ValuePattern().Matches(text).Select(match => match.Value)];

    [GeneratedRegex(@"\{\w+\}")]
    private static partial Regex ValuePattern();
}
