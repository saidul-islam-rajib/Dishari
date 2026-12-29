using Platform.Accounts.Domain.Phones;

namespace Platform.Accounts.Tests.Phones;

public sealed class PhoneValueTests
{
    public static TheoryData<string> WrongInstallIds =>
    [
        string.Empty,
        "not-an-id",
        Guid.Empty.ToString(),
        Guid.CreateVersion7().ToString(),
        Guid.NewGuid().ToString("N"),
        $"{{{Guid.NewGuid()}}}",
        $" {Guid.NewGuid()}",
        "203.0.113.7",
    ];

    [Theory]
    [InlineData(null)]
    [MemberData(nameof(WrongInstallIds))]
    public void An_install_id_must_be_random_and_well_formed(string? value) =>
        InstallId.Create(value).Errors.ShouldHaveSingleItem().Code.ShouldBe(PhoneErrorCodes.WrongInstallId);

    [Theory]
    [InlineData(31, false)]
    [InlineData(32, true)]
    [InlineData(33, false)]
    public void A_secret_has_one_length(int bytes, bool accepted) =>
        PhoneSecret.Create(PhoneSamples.Secret(bytes)).Succeeded.ShouldBe(accepted);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64!")]
    public void A_malformed_secret_is_refused(string? value) => PhoneSecret.Create(value).Succeeded.ShouldBeFalse();

    [Fact]
    public void A_secret_never_shows_in_text()
    {
        var secret = PhoneSamples.Secret();

        PhoneSecret.Create(secret).Value.ToString().ShouldNotContain(secret);
    }

    [Theory]
    [InlineData("1.2.3", true)]
    [InlineData("0.0.0", true)]
    [InlineData("1.2", false)]
    [InlineData("1.2.3.4", false)]
    [InlineData("1.2.x", false)]
    [InlineData("1.-2.3", false)]
    [InlineData("1..3", false)]
    [InlineData("1.2.99999999999", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void An_app_version_has_three_numbers(string? value, bool accepted) =>
        AppVersion.Create(value).Succeeded.ShouldBe(accepted);

    [Fact]
    public void App_versions_compare_as_numbers()
    {
        var older = AppVersion.Create("1.9.0").Value;
        var newer = AppVersion.Create("1.10.0").Value;

        (older < newer).ShouldBeTrue();
        (newer > older).ShouldBeTrue();
        (older <= AppVersion.Create("1.9.0").Value).ShouldBeTrue();
        (older >= newer).ShouldBeFalse();
        older.ShouldBe(AppVersion.Create("1.9.0").Value);
        older.CompareTo(null).ShouldBePositive();
    }
}
