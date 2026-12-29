using System.Reflection;
using Platform.Dangers;
using Platform.Dangers.Catalog;
using Platform.Live.Domain;
using Platform.Live.Domain.DangerTypes;
using Platform.Live.Infrastructure.DangerTypes;

namespace Platform.Live.Tests.DangerTypes;

public sealed class DangerTypeRuleTests
{
    private static readonly WarningWords _words = DangerTypeFile.ReadWords();

    [Theory]
    [InlineData("Pothole on the left")]
    [InlineData("Move RIGHT, pothole")]
    [InlineData("Danger ahead,brake")]
    [InlineData("Swerve!")]
    [InlineData("Road blocked by police")]
    [InlineData("Protest ahead")]
    [InlineData("The track is clear")]
    public void A_warning_never_names_a_side_a_group_a_hard_move_or_safety(string warning) =>
        CodeOf(Create(warning: warning)).ShouldBe(DangerTypeErrorCodes.RefusedWord);

    [Theory]
    [InlineData("Rail crossing ahead, look both ways")]
    [InlineData("Leftover bricks ahead, slow down")]
    public void Only_whole_words_are_refused(string warning) =>
        Create(warning: warning).Check(_words).Succeeded.ShouldBeTrue();

    [Theory]
    [InlineData("", "Pothole ahead")]
    [InlineData("Pothole", " ")]
    public void A_type_needs_a_name_and_a_warning(string name, string warning) =>
        CodeOf(Create(name, warning)).ShouldBe(DangerTypeErrorCodes.NoText);

    [Fact]
    public void A_warning_is_short_enough_to_say_and_its_name_follows_the_same_rules()
    {
        CodeOf(Create(warning: string.Join(' ', Enumerable.Repeat("slow", 11)))).ShouldBe(DangerTypeErrorCodes.TooManyWords);
        Create(warning: string.Join(' ', Enumerable.Repeat("slow", 10))).Check(_words).Succeeded.ShouldBeTrue();
        CodeOf(Create(name: "Police check")).ShouldBe(DangerTypeErrorCodes.RefusedWord);
    }

    [Fact]
    public void Every_real_warning_exists_in_every_language_and_says_what_was_agreed()
    {
        var types = new DangerTypeFile().All;
        var root = typeof(DangerTypeRuleTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "RepositoryRoot").Value!;
        var languages = Directory.GetFiles(Path.Combine(root, "config", "languages"), "*.json")
            .Select(Path.GetFileNameWithoutExtension)
            .ToArray();

        languages.ShouldNotBeEmpty();
        types.ShouldAllBe(type => languages.All(language => type.Texts.ContainsKey(language!)));
        types.ShouldAllBe(type => type.Texts["en"].Warning.Contains("ahead"));
        types.Single(type => type.Key == "rail_crossing").Texts["en"].Warning.ShouldContain("look both ways");
        types.Single(type => type.Key == "road_block").Texts["en"].Warning.ShouldBe("Road blocked ahead");
    }

    [Theory]
    [InlineData("Several potholes on the left", DangerTypeErrorCodes.RefusedWord)]
    [InlineData(" ", DangerTypeErrorCodes.NoText)]
    public void The_text_for_several_dangers_follows_the_same_rules(string several, string code) =>
        CodeOf(Create() with { Texts = new Dictionary<string, DangerText> { ["en"] = new("Pothole", "Pothole ahead", several) } })
            .ShouldBe(code);

    [Fact]
    public void A_type_needs_at_least_one_language_and_only_checked_ones()
    {
        var type = Create();
        CodeOf(type with { Texts = new Dictionary<string, DangerText>() }).ShouldBe(DangerTypeErrorCodes.NoText);
        CodeOf(type with { Texts = new Dictionary<string, DangerText> { ["xx"] = new("Name", "Warning") } })
            .ShouldBe(DangerTypeErrorCodes.NoText);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Pot hole")]
    [InlineData("pothole1")]
    public void A_wrong_key_is_refused(string key) =>
        CodeOf(Create() with { Key = key }).ShouldBe(DangerTypeErrorCodes.WrongKey);

    [Theory]
    [InlineData(5, 0, 10)]
    [InlineData(5, 6, 10)]
    [InlineData(11, 6, 10)]
    public void Wrong_limits_are_refused(int usual, int minimum, int maximum)
    {
        var limits = new TimeLimits(usual, minimum, maximum);
        CodeOf(Create() with { EndsAfterMinutes = limits }).ShouldBe(DangerTypeErrorCodes.WrongLimits);
        CodeOf(Create() with { RecheckAfterHours = limits }).ShouldBe(DangerTypeErrorCodes.WrongLimits);
    }

    [Fact]
    public void A_file_with_a_wrong_or_repeated_type_stops_the_start()
    {
        Should.Throw<InvalidOperationException>(() => new DangerTypeFile([Create(), Create()], _words))
            .Message.ShouldContain("twice");
        Should.Throw<InvalidOperationException>(() => new DangerTypeFile([Create(warning: "Go left")], _words))
            .Message.ShouldContain("left");
    }

    [Fact]
    public void The_real_file_holds_the_agreed_types()
    {
        var types = new DangerTypeFile().All.ToDictionary(type => type.Key);

        types["pothole"].CanBeMuted.ShouldBeFalse();
        types["open_manhole"].CanBeMuted.ShouldBeFalse();
        types["open_manhole"].ClosedByVisit.ShouldBeTrue();
        types["pothole"].Texts["en"].Several.ShouldBe("Several potholes ahead, slow down");
        types["road_block"].Texts["en"].Several.ShouldBeNull();
        types["speed_breaker"].CanBeMuted.ShouldBeTrue();
        types["construction"].RecheckAfterHours!.Default.ShouldBe(48);
        types["road_block"].EndsAfterMinutes!.Default.ShouldBe(60);
        types.Values.Where(type => type.EndsAfterMinutes is not null).Select(type => type.Key).ShouldBe(["road_block"]);
        types["too_fast"].Placed.ShouldBeFalse();
    }

    private static string CodeOf(DangerTypeDefinition type) => type.Check(_words).Errors.ShouldHaveSingleItem().Code;

    private static DangerTypeDefinition Create(string name = "Pothole", string warning = "Pothole ahead") => new()
    {
        Key = "pothole",
        Texts = new Dictionary<string, DangerText> { ["en"] = new(name, warning) },
    };
}
