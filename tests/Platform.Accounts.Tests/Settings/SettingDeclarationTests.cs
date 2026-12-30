using System.Reflection;
using Platform.Accounts.Application;
using Platform.Accounts.Application.Settings;
using Platform.Application;
using Platform.Settings.Contracts;

namespace Platform.Accounts.Tests.Settings;

public sealed class SettingDeclarationTests
{
    public static TheoryData<string> Files { get; } = [.. typeof(SettingDeclarationTests).Assembly.GetManifestResourceNames()
        .Where(name => name.StartsWith("every-setting/", StringComparison.Ordinal))];

    [Fact]
    public void Every_setting_in_the_code_is_declared_and_every_declared_one_is_used() =>
        SettingSamples.Own.Select(setting => setting.Key).ShouldBe(
            typeof(AccountSettings).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(field => (string)field.GetRawConstantValue()!),
            ignoreOrder: true);

    [Theory]
    [MemberData(nameof(Files))]
    public void Every_settings_file_of_every_service_is_accepted(string file) =>
        SettingDeclarations.ReadFrom(typeof(SettingDeclarationTests).Assembly, file)
            .Where(setting => !SettingDefiner.ToDefinition(setting).Succeeded)
            .Select(setting => setting.Key)
            .ShouldBeEmpty();

    [Fact]
    public void Values_are_read_in_their_own_type()
    {
        var values = new SettingValues(new Dictionary<string, string>
        {
            ["a"] = "true",
            ["b"] = "12",
            ["c"] = "1.5",
            ["d"] = " BD, SG ,,",
        });

        values.Switch("a").ShouldBeTrue();
        values.WholeNumber("b").ShouldBe(12);
        values.Seconds("b").ShouldBe(TimeSpan.FromSeconds(12));
        values.Number("c").ShouldBe(1.5m);
        values.List("d").ShouldBe(["BD", "SG"]);
        Should.Throw<KeyNotFoundException>(() => values.Text("e")).Message.ShouldContain("e");
    }
}
