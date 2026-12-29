using Platform.Accounts.Domain.Settings;

namespace Platform.Accounts.Tests.Settings;

public sealed class SettingRulesTests
{
    private static readonly SettingRules _whole = new(SettingKind.WholeNumber, Minimum: 10, Maximum: 100);
    private static readonly SettingRules _number = new(SettingKind.Number, Minimum: -1.5m, Maximum: 2.5m);
    private static readonly SettingRules _text = new(SettingKind.Text, MaximumLength: 5);
    private static readonly SettingRules _choice = new(SettingKind.Choice, Choices: ["voice", "text"]);

    [Theory]
    [InlineData("10", "10")]
    [InlineData("100", "100")]
    [InlineData("50.0", "50")]
    [InlineData("050", "50")]
    public void A_whole_number_within_its_limits_is_accepted(string value, string stored) =>
        _whole.Check(value).Value.ShouldBe(stored);

    [Theory]
    [InlineData("9", SettingErrorCodes.TooSmall)]
    [InlineData("-50", SettingErrorCodes.TooSmall)]
    [InlineData("101", SettingErrorCodes.TooLarge)]
    [InlineData("10.5", SettingErrorCodes.NotWholeNumber)]
    [InlineData("ten", SettingErrorCodes.NotNumber)]
    [InlineData("1,000", SettingErrorCodes.NotNumber)]
    [InlineData("1e1", SettingErrorCodes.NotNumber)]
    [InlineData("NaN", SettingErrorCodes.NotNumber)]
    [InlineData(" 50", SettingErrorCodes.NotNumber)]
    [InlineData("99999999999999999999999999999999", SettingErrorCodes.NotNumber)]
    [InlineData("", SettingErrorCodes.Empty)]
    [InlineData(null, SettingErrorCodes.Empty)]
    public void A_wrong_whole_number_is_refused(string? value, string code) =>
        _whole.Check(value).Errors.ShouldHaveSingleItem().Code.ShouldBe(code);

    [Theory]
    [InlineData("-1.5", true)]
    [InlineData("2.5", true)]
    [InlineData("0", true)]
    [InlineData("-1.51", false)]
    [InlineData("2.51", false)]
    public void A_number_stays_within_its_limits(string value, bool accepted) =>
        _number.Check(value).Succeeded.ShouldBe(accepted);

    [Fact]
    public void A_refusal_names_the_limit()
    {
        _whole.Check("9").Errors[0].Details["minimum"].ShouldBe(10m);
        _whole.Check("101").Errors[0].Details["maximum"].ShouldBe(100m);
        _text.Check("123456").Errors[0].Details["maximum"].ShouldBe(5);
    }

    [Theory]
    [InlineData("12345", null)]
    [InlineData("পথ", null)]
    [InlineData("123456", SettingErrorCodes.TooLong)]
    [InlineData("   ", SettingErrorCodes.Empty)]
    public void A_text_stays_within_its_length(string value, string? code) =>
        _text.Check(value).Errors.Select(error => error.Code).ShouldBe(code is null ? [] : [code]);

    [Theory]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("12345", "12345")]
    [InlineData("   ", null)]
    [InlineData("123456", null)]
    public void A_text_can_be_left_empty_only_when_that_is_allowed(string? value, string? stored)
    {
        var result = new SettingRules(SettingKind.Text, MaximumLength: 5, MayBeEmpty: true).Check(value);

        result.Succeeded.ShouldBe(stored is not null);
        (result.Succeeded ? result.Value : null).ShouldBe(stored);
        new SettingRules(SettingKind.Text, MaximumLength: 5, MayBeEmpty: true).ShouldNotBe(_text);
    }

    [Theory]
    [InlineData("voice", true)]
    [InlineData("Voice", false)]
    [InlineData("smell", false)]
    public void A_choice_comes_from_the_list(string value, bool accepted) =>
        _choice.Check(value).Succeeded.ShouldBe(accepted);

    [Theory]
    [InlineData("true", "true")]
    [InlineData("False", "false")]
    [InlineData("yes", null)]
    [InlineData("1", null)]
    public void A_switch_is_on_or_off(string value, string? stored)
    {
        var result = new SettingRules(SettingKind.Switch).Check(value);

        result.Succeeded.ShouldBe(stored is not null);

        if (stored is not null)
        {
            result.Value.ShouldBe(stored);
        }
    }

    [Fact]
    public void Rules_with_the_same_choices_are_equal()
    {
        var same = new SettingRules(SettingKind.Choice, Choices: ["voice", "text"]);

        same.ShouldBe(_choice);
        same.GetHashCode().ShouldBe(_choice.GetHashCode());
        new SettingRules(SettingKind.Choice, Choices: ["text", "voice"]).ShouldNotBe(_choice);
        _whole.ShouldNotBe(_choice);
    }
}
