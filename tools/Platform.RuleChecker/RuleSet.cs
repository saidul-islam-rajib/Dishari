using System.Text.Json;
using System.Text.Json.Serialization;

namespace Platform.RuleChecker;

public sealed record CommentBlock(string Start, string End);

public sealed record LanguageRule(
    string Name,
    IReadOnlyList<string> Files,
    bool Code = false,
    IReadOnlyList<string>? LineComments = null,
    IReadOnlyList<string>? SpacedLineComments = null,
    IReadOnlyList<CommentBlock>? BlockComments = null,
    IReadOnlyList<string>? Strings = null);

public sealed record AcceptedCase(IReadOnlyList<string> Files, IReadOnlyList<string> Rules, string Reason);

public sealed record RuleSet(
    string BannedWordsVariable,
    string BannedWordsGitSetting,
    IReadOnlyList<LanguageRule> Languages,
    IReadOnlyList<string> UnfinishedMarkers,
    IReadOnlyList<string> Secrets,
    IReadOnlyList<string> FixedAddresses,
    IReadOnlyList<string> AllowedAddresses,
    IReadOnlyList<string> CommitMessages,
    IReadOnlyList<AcceptedCase> Exceptions)
{
    private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    public static RuleSet Parse(string json) =>
        JsonSerializer.Deserialize<RuleSet>(json, _options)
        ?? throw new JsonException("The rule list is empty.");
}
