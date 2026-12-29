using Platform.Accounts.Domain.Settings;

namespace Platform.Accounts.Tests.Settings;

public sealed class SettingTests
{
    [Theory]
    [InlineData("holes.distance", true)]
    [InlineData("holes.warning_metres.night2", true)]
    [InlineData("holes", false)]
    [InlineData("Holes.distance", false)]
    [InlineData("holes..distance", false)]
    [InlineData("holes.distance\n", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void A_key_has_one_form(string? key, bool accepted) => SettingKey.Create(key).Succeeded.ShouldBe(accepted);

    [Fact]
    public void A_key_has_a_longest_length()
    {
        var longest = "a." + new string('b', SettingKey.MaximumLength - 2);

        SettingKey.Create(longest).Succeeded.ShouldBeTrue();
        SettingKey.Create(longest + "b").Succeeded.ShouldBeFalse();
    }

    public static TheoryData<SettingRules> IncompleteRules =>
    [
        new SettingRules(SettingKind.WholeNumber),
        new SettingRules(SettingKind.WholeNumber, Minimum: 1),
        new SettingRules(SettingKind.Number, Minimum: 2, Maximum: 1),
        new SettingRules(SettingKind.Text),
        new SettingRules(SettingKind.Text, MaximumLength: 0),
        new SettingRules(SettingKind.Choice),
        new SettingRules(SettingKind.Choice, Choices: []),
        new SettingRules(SettingKind.Choice, Choices: ["a", "a"]),
    ];

    [Theory]
    [MemberData(nameof(IncompleteRules))]
    public void A_setting_without_limits_is_refused(SettingRules rules) =>
        SettingDefinition.Create(SettingSamples.Key, rules, "1", SettingAudience.Services, SettingSamples.Texts)
            .Errors.ShouldHaveSingleItem().Code.ShouldBe(SettingErrorCodes.WrongLimits);

    [Fact]
    public void An_unsafe_default_is_refused() => SettingDefinition.Create(
        SettingSamples.Key,
        new SettingRules(SettingKind.WholeNumber, 50, 500),
        "5",
        SettingAudience.Services,
        SettingSamples.Texts).Errors.ShouldHaveSingleItem().Code.ShouldBe(SettingErrorCodes.TooSmall);

    [Fact]
    public void A_new_setting_starts_with_its_default()
    {
        var setting = Create();

        setting.Value.ShouldBe("150");
        setting.Version.ShouldBe(1);
        setting.DomainEvents.ShouldHaveSingleItem().ShouldBeOfType<SettingChanged>().Setting.ShouldBe(setting);
    }

    [Fact]
    public void An_unsafe_value_changes_nothing()
    {
        var setting = Create();

        setting.Change("5", SettingSamples.Stamp()).Succeeded.ShouldBeFalse();

        setting.Value.ShouldBe("150");
        setting.Version.ShouldBe(1);
        setting.DomainEvents.Count.ShouldBe(1);
    }

    [Fact]
    public void The_same_value_is_not_a_change() =>
        Create().Change("150.0", SettingSamples.Stamp()).Errors[0].Code.ShouldBe(SettingErrorCodes.Unchanged);

    [Fact]
    public void A_safe_value_is_kept()
    {
        var setting = Create();

        setting.Change("200", SettingSamples.Stamp()).Succeeded.ShouldBeTrue();

        setting.Value.ShouldBe("200");
        setting.Version.ShouldBe(2);
    }

    [Fact]
    public void A_new_default_replaces_only_an_untouched_value()
    {
        var untouched = Create();
        var changed = Create();
        changed.Change("200", SettingSamples.Stamp());

        untouched.Redefine(SettingSamples.Define(value: "175"), SettingSamples.Service, SettingSamples.Stamp());
        changed.Redefine(SettingSamples.Define(value: "175"), SettingSamples.Service, SettingSamples.Stamp());

        untouched.Value.ShouldBe("175");
        changed.Value.ShouldBe("200");
        changed.DefaultValue.ShouldBe("175");
        changed.Version.ShouldBe(2);
    }

    [Fact]
    public void A_value_outside_new_limits_returns_to_the_default()
    {
        var setting = Create();
        setting.Change("500", SettingSamples.Stamp());

        setting.Redefine(SettingSamples.Define(maximum: 400), SettingSamples.Service, SettingSamples.Stamp());

        setting.Value.ShouldBe("150");
        setting.Version.ShouldBe(3);
    }

    [Fact]
    public void The_same_definition_again_changes_nothing()
    {
        var setting = Create();

        setting.Redefine(SettingSamples.Define(), SettingSamples.Service, SettingSamples.Stamp()).Succeeded.ShouldBeTrue();

        setting.Version.ShouldBe(1);
    }

    [Fact]
    public void A_new_audience_is_a_change()
    {
        var setting = Create();

        setting.Redefine(
            SettingSamples.Define(audience: SettingAudience.Services), SettingSamples.Service, SettingSamples.Stamp());

        setting.Version.ShouldBe(2);
    }

    [Fact]
    public void A_service_cannot_take_the_setting_of_another() =>
        Create().Redefine(SettingSamples.Define(), "rides", SettingSamples.Stamp())
            .Errors[0].Code.ShouldBe(SettingErrorCodes.OwnedByAnotherService);

    private static Setting Create() =>
        Setting.Define(SettingSamples.Define(), SettingSamples.Service, SettingSamples.Stamp());
}
