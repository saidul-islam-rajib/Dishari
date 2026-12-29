using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Platform.Testing;

namespace Platform.Deploy.Checks;

public sealed class SignUpChecks(DeployedPlatform platform)
{
    private const string Order = "codes.order";
    private const string WhatsAppOn = "codes.whatsapp_on";
    private const string SmsOn = "codes.sms_on";
    private const string Off = "false";
    private const string Sms = "Sms";
    private const string Email = "Email";
    private const string LastWay = "codes.last_channel";
    private const string NumberNeeded = "ages.number_needed";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Each_new_sign_up_uses_the_way_that_admins_put_first()
    {
        var admin = (await platform.OpenOwnerAsync()).Client;
        var usual = await ReadValueAsync(admin, Order);
        await SignUpAsync(PlatformClient.NewNumber(), PlatformClient.WhatsApp);

        try
        {
            await PutFirstAsync(admin, usual, Sms);
            await SignUpAsync(PlatformClient.NewNumber(), Sms);

            await PutFirstAsync(admin, usual, Email);
            await SignUpAsync(NewEmail(), Email);
            await SignUpAsync(PlatformClient.NewNumber(), PlatformClient.WhatsApp);
        }
        finally
        {
            await PlatformClient.ChangeSettingAsync(admin, Order, usual);
            await Task.Delay(PlatformClient.SettingsArrive, Token);
        }
    }

    [Fact]
    public async Task The_last_way_to_reach_a_number_stays_on()
    {
        var admin = (await platform.OpenOwnerAsync()).Client;
        var usual = await ReadValueAsync(admin, WhatsAppOn);
        await PlatformClient.ChangeSettingAsync(admin, WhatsAppOn, Off);

        try
        {
            var version = (await PlatformClient.ReadSettingAsync(admin, SmsOn)).GetProperty("version").GetInt32();
            using var answer = await admin.PutAsJsonAsync(
                "admin/settings", new { key = SmsOn, value = Off, version, reason = "Check" }, Token);

            answer.IsSuccessStatusCode.ShouldBeFalse();
            (await answer.Content.ReadAsStringAsync(Token)).ShouldContain(LastWay);
        }
        finally
        {
            await PlatformClient.ChangeSettingAsync(admin, WhatsAppOn, usual);
            await Task.Delay(PlatformClient.SettingsArrive, Token);
        }
    }

    [Fact]
    public async Task An_email_account_uploads_only_after_a_number_is_confirmed()
    {
        var person = await SignUpAsync(NewEmail(), Email);
        var picture = await File.ReadAllBytesAsync(
            Path.Combine(DeployedPlatform.Root, "tests", "pictures", "road.jpg"), Token);

        using var age = await person.PostAsJsonAsync("account/age", new { birthDate = "1990-01-01" }, Token);
        age.IsSuccessStatusCode.ShouldBeFalse();
        (await age.Content.ReadAsStringAsync(Token)).ShouldContain(NumberNeeded);
        using var upload = await person.PostAsJsonAsync(
            PlatformClient.InEvidence("uploads"), PlatformClient.DescribeUpload(Guid.CreateVersion7(), picture), Token);
        upload.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await platform.People.ConfirmNumberAsync(person, PlatformClient.NewNumber());
        await PlatformClient.StateAgeAsync(person);
        (await PlatformClient.UploadAsync(person, picture)).ShouldNotBe(Guid.Empty);
    }

    private static string NewEmail() => $"{Guid.NewGuid():N}@example.com";

    private static async Task<string> ReadValueAsync(HttpClient admin, string key) =>
        (await PlatformClient.ReadSettingAsync(admin, key)).GetProperty("value").GetString()!;

    private static async Task PutFirstAsync(HttpClient admin, string usual, string way)
    {
        var others = usual.Split(", ").Where(other => other != way);
        await PlatformClient.ChangeSettingAsync(admin, Order, string.Join(", ", others.Prepend(way)));
        await Task.Delay(PlatformClient.SettingsArrive, Token);
    }

    private async Task<HttpClient> SignUpAsync(string address, string channel)
    {
        var person = await platform.People.SignUpAsync(address, "Mitu", channel);
        var account = await PlatformClient.SendAsync(person, HttpMethod.Get, "account");
        account.GetProperty("name").GetString().ShouldBe("Mitu");
        return person;
    }
}
