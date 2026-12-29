using Platform.Accounts.Domain.Accounts;

namespace Platform.Accounts.Tests.Codes;

public sealed class EmailAddressTests
{
    [Theory]
    [InlineData("salma@example.com", "salma@example.com")]
    [InlineData("  Salma.Akter+Ride@Mail.Example.COM ", "salma.akter+ride@mail.example.com")]
    [InlineData("a@b-c.bd", "a@b-c.bd")]
    public void A_full_address_is_read_in_small_letters(string text, string expected) =>
        EmailAddress.Create(text).Value.Value.ShouldBe(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("salma")]
    [InlineData("salma@")]
    [InlineData("@example.com")]
    [InlineData("salma@example")]
    [InlineData("salma@@example.com")]
    [InlineData("salma@example..com")]
    [InlineData("salma@[127.0.0.1]")]
    [InlineData("salma akter@example.com")]
    [InlineData("Salma <salma@example.com>")]
    [InlineData("salma@example.com, nila@example.com")]
    [InlineData("salma@example.com\r\nBcc: nila@example.com")]
    [InlineData("সালমা@example.com")]
    public void Anything_else_is_refused(string? text)
    {
        var error = EmailAddress.Create(text).Errors.ShouldHaveSingleItem();

        error.Code.ShouldBe(AccountErrorCodes.WrongEmail);
        error.Field.ShouldBe("email");
    }

    [Fact]
    public void The_length_has_a_limit()
    {
        const string end = "@example.com";
        var longest = string.Join('.', Enumerable.Repeat(new string('a', 40), 10))[..(EmailAddress.MaximumLength - end.Length)].TrimEnd('.');

        EmailAddress.Create(longest + end).Succeeded.ShouldBeTrue();
        EmailAddress.Create(new string('a', EmailAddress.MaximumLength) + end).Succeeded.ShouldBeFalse();
    }

    [Fact]
    public void Logs_never_show_the_whole_address() =>
        EmailAddress.Create("salma@example.com").Value.ToString().ShouldBe("s…@example.com");
}
