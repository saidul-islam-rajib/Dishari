using System.Text.RegularExpressions;

namespace Platform.Repository.Tests;

public sealed class DesignTests
{
    private const string Dashboard = "web/admin/src";
    private const string Colour = "#[0-9a-fA-F]{6}";
    private const string Phone = "mobile/shared/src";

    public static TheoryData<string> DashboardScreens =>
        Find(Dashboard, "*.tsx", path => !path.Contains(".test.", StringComparison.Ordinal)
            && !path.StartsWith($"{Dashboard}/shared/ui/", StringComparison.Ordinal)
            && !path.StartsWith($"{Dashboard}/shared/map/", StringComparison.Ordinal));

    public static TheoryData<string> StyleSheets => Find(Dashboard, "*.css", _ => true);

    public static TheoryData<string> PhoneScreens =>
        Find(Phone, "*.kt", path => path.Contains("Main/", StringComparison.Ordinal)
            && !path.Contains("/platform/app/looks/", StringComparison.Ordinal));

    [Theory]
    [MemberData(nameof(DashboardScreens))]
    public void A_dashboard_screen_holds_no_fixed_values(string path) =>
        FindBreaks(DesignRules.DashboardScreen, Read(path)).ShouldBeEmpty();

    [Theory]
    [MemberData(nameof(StyleSheets))]
    public void A_style_sheet_takes_its_values_from_the_design_file(string path) =>
        FindBreaks(DesignRules.StyleSheet, Read(path)).ShouldBeEmpty();

    [Theory]
    [MemberData(nameof(PhoneScreens))]
    public void A_phone_screen_holds_no_fixed_values(string path) =>
        FindBreaks(DesignRules.PhoneScreen, Read(path)).ShouldBeEmpty();

    [Theory]
    [InlineData("<p className=\"big\">{write(\"a\")}</p>", "Own style")]
    [InlineData("<p style={{ margin: 1 }} />", "Own style")]
    [InlineData("const color = \"#ff0000\";", "Fixed colour")]
    [InlineData("const color = \"rgb(1 2 3)\";", "Fixed colour")]
    [InlineData("<Button look=\"plain\">Save it</Button>", "Fixed text")]
    [InlineData("<p>\n  Save\n</p>", "Fixed text")]
    [InlineData("<input aria-label=\"Name\" />", "Fixed name")]
    public void A_fixed_value_in_a_dashboard_screen_is_found(string content, string rule) =>
        FindBreaks(DesignRules.DashboardScreen, content).ShouldHaveSingleItem().ShouldStartWith(rule);

    [Theory]
    [InlineData("<a href=\"#content\">{write(\"dashboard.skip\")}</a>")]
    [InlineData("<Cards title=\"dashboard.sign_up_with\" keys={[key]} />")]
    [InlineData("const isLate = (a: number) => a > 3 && a < 5;")]
    [InlineData("const read = async (): Promise<Reader> => load<Reader>(path);")]
    public void A_dashboard_screen_without_fixed_values_is_accepted(string content) =>
        FindBreaks(DesignRules.DashboardScreen, content).ShouldBeEmpty();

    [Theory]
    [InlineData("a { color: #fff; }", "Fixed colour")]
    [InlineData("a { background: rgb(0 0 0 / 60%); }", "Fixed colour")]
    [InlineData("a { font-family: Arial; }", "Fixed letter")]
    [InlineData("a { font-size: 14px; }", "Fixed size")]
    [InlineData("a { padding: 0 1rem; }", "Fixed space")]
    public void A_fixed_value_in_a_style_sheet_is_found(string content, string rule) =>
        FindBreaks(DesignRules.StyleSheet, content).ShouldHaveSingleItem().ShouldStartWith(rule);

    [Theory]
    [InlineData("a { color: var(--main); font-size: var(--size-text); padding: 0 var(--space-small); }")]
    [InlineData("html { font-size: 100%; }")]
    public void A_style_sheet_with_names_is_accepted(string content) =>
        FindBreaks(DesignRules.StyleSheet, content).ShouldBeEmpty();

    [Theory]
    [InlineData("Modifier.padding(12.dp)", "Fixed size")]
    [InlineData("val size = 1.5f.sp", "Fixed size")]
    [InlineData("Color(0xFF00FF00)", "Fixed colour")]
    [InlineData("Color.Red", "Fixed colour")]
    [InlineData("style = MaterialTheme.typography.bodySmall", "Own style")]
    [InlineData("import androidx.compose.material3.Button", "Unshared part")]
    [InlineData("Words(\"Save it\")", "Fixed text")]
    [InlineData("ActionButton(\n    \"Save\",", "Fixed text")]
    [InlineData("contentDescription = \"Map\"", "Fixed name")]
    public void A_fixed_value_in_a_phone_screen_is_found(string content, string rule) =>
        FindBreaks(DesignRules.PhoneScreen, content).ShouldHaveSingleItem().ShouldStartWith(rule);

    [Theory]
    [InlineData("import androidx.compose.material3.Scaffold")]
    [InlineData("Words(texts.write(\"app.save\"), Modifier.padding(Looks.spaces.small))")]
    [InlineData("contentDescription = texts.write(\"app.map\")")]
    public void A_phone_screen_without_fixed_values_is_accepted(string content) =>
        FindBreaks(DesignRules.PhoneScreen, content).ShouldBeEmpty();

    [Fact]
    public void The_icon_of_the_dashboard_uses_only_colours_of_the_design()
    {
        var colours = Regex.Matches(Read("config/design.json"), Colour).Select(match => match.Value.ToUpperInvariant());

        Regex.Matches(Read("web/admin/public/icon.svg"), Colour)
            .Select(match => match.Value.ToUpperInvariant())
            .Except(colours)
            .ShouldBeEmpty();
    }

    private static IEnumerable<string> FindBreaks(IEnumerable<DesignRule> rules, string content) =>
        rules.SelectMany(rule => rule.FindBreaks(content));

    private static string Read(string path) => File.ReadAllText(Path.Combine(RepositoryFiles.Root, path));

    private static TheoryData<string> Find(string folder, string pattern, Func<string, bool> isWanted) =>
        new(Directory.EnumerateFiles(Path.Combine(RepositoryFiles.Root, folder), pattern, SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(RepositoryFiles.Root, path).Replace('\\', '/'))
            .Where(isWanted));
}
