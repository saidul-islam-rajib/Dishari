using Platform.Accounts.Domain.Accounts;
using Platform.Accounts.Infrastructure.Accounts;
using Platform.Contacts;

namespace Platform.Accounts.Tests.Codes;

public sealed class PhoneNumberTests
{
    private readonly PhoneNumberReader _reader = new();

    [Theory]
    [InlineData("01712345678")]
    [InlineData("+8801712345678")]
    [InlineData("8801712345678")]
    [InlineData("+880 1712-345678")]
    [InlineData(" 01712 345 678 ")]
    [InlineData("০১৭১২৩৪৫৬৭৮")]
    [InlineData("+88001712345678")]
    public void Every_way_to_write_a_number_gives_one_form(string text) =>
        _reader.Read(text, ["BD"]).Value.Value.ShouldBe("+8801712345678");

    [Theory]
    [InlineData(null, PhoneNumberErrorCodes.Wrong)]
    [InlineData("", PhoneNumberErrorCodes.Wrong)]
    [InlineData("salma", PhoneNumberErrorCodes.Wrong)]
    [InlineData("0171234567", PhoneNumberErrorCodes.Wrong)]
    [InlineData("017123456789", PhoneNumberErrorCodes.Wrong)]
    [InlineData("0255012345", PhoneNumberErrorCodes.Wrong)]
    [InlineData("+6581234567", PhoneNumberErrorCodes.CountryNotServed)]
    public void A_wrong_number_is_refused(string? text, string code) =>
        _reader.Read(text, ["BD"]).Errors.ShouldHaveSingleItem().Code.ShouldBe(code);

    [Fact]
    public void Another_country_can_be_served_by_a_setting() =>
        _reader.Read("+6581234567", ["BD", "SG"]).Value.Value.ShouldBe("+6581234567");

    [Fact]
    public void Without_a_country_only_an_international_number_is_read() =>
        _reader.Read("01712345678", []).Succeeded.ShouldBeFalse();

    [Fact]
    public void A_number_is_hidden_in_text()
    {
        var number = PhoneNumber.Create("+8801712345678").Value;

        $"{number}".ShouldBe("…78");
        PhoneNumber.Create("01712345678").Succeeded.ShouldBeFalse();
        PhoneNumber.Create(null).Succeeded.ShouldBeFalse();
    }

    [Theory]
    [InlineData("  Salma   Akter ", "Salma Akter")]
    [InlineData("সালমা", "সালমা")]
    [InlineData("O'Neil-Rahman", "O'Neil-Rahman")]
    public void A_name_is_tidied(string text, string name) => PersonName.Create(text).Value.Value.ShouldBe(name);

    [Theory]
    [InlineData(null, AccountErrorCodes.NameNeeded)]
    [InlineData(" ", AccountErrorCodes.NameNeeded)]
    [InlineData("123", AccountErrorCodes.WrongName)]
    [InlineData("Sal\u0007ma", AccountErrorCodes.WrongName)]
    public void A_wrong_name_is_refused(string? text, string code) =>
        PersonName.Create(text).Errors.ShouldHaveSingleItem().Code.ShouldBe(code);

    [Fact]
    public void A_name_has_a_longest_length()
    {
        PersonName.Create(new string('a', PersonName.MaximumLength)).Succeeded.ShouldBeTrue();
        PersonName.Create(new string('a', PersonName.MaximumLength + 1)).Succeeded.ShouldBeFalse();
        $"{PersonName.Create("Salma").Value}".ShouldNotContain("Salma");
    }
}
