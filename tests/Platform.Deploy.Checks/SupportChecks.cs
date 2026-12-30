using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Platform.Testing;

namespace Platform.Deploy.Checks;

internal sealed record AgreedContact(Guid Id, string Number);

public sealed class SupportChecks(DeployedPlatform platform)
{
    private const string CodeDigits = "emergency.contact_code_digits";
    private const string Told = "Sent";
    private static readonly string _inbox = PlatformClient.InSupport("pretend/messages");
    private static readonly TimeSpan _limit = TimeSpan.FromMinutes(1);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_contact_who_agreed_is_told_once_when_the_rider_raises_an_alert()
    {
        var owner = await platform.OpenOwnerAsync();
        var rider = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Tania");
        var contact = await AddContactAsync(platform, owner, rider);
        var before = await CountMessagesAsync(rider, contact.Number);
        var id = Guid.CreateVersion7();
        var alert = new
        {
            id,
            source = "Button",
            raisedAt = DateTimeOffset.UtcNow,
            place = new { latitude = 23.76, longitude = 90.39, accuracyMetres = 8.0, at = DateTimeOffset.UtcNow },
            language = "en",
        };

        await PlatformClient.SendAsync(rider, HttpMethod.Post, PlatformClient.InSupport("alerts"), alert);
        await PlatformClient.SendAsync(rider, HttpMethod.Post, PlatformClient.InSupport("alerts"), alert);

        (await Eventually.IsTrueAsync(
            async () => (await PlatformClient.SendAsync(rider, HttpMethod.Get, PlatformClient.InSupport($"alerts/{id}")))
                .GetProperty("messages").EnumerateArray().Single().GetProperty("state").GetString() == Told,
            Token,
            _limit)).ShouldBeTrue();
        (await CountMessagesAsync(rider, contact.Number)).ShouldBe(before + 1);
    }

    [Fact]
    public async Task An_alert_that_waited_for_the_server_reaches_a_contact_and_the_team_and_is_closed()
    {
        var owner = await platform.OpenOwnerAsync();
        await PlatformClient.SendAsync(owner.Client, HttpMethod.Post, InTeam("duty/end"), new { });
        var rider = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Tania");
        var called = await AddContactAsync(platform, owner, rider);
        var toldByPhone = await AddContactAsync(platform, owner, rider);
        var id = Guid.CreateVersion7();
        var raisedAt = DateTimeOffset.UtcNow;
        var alert = new { id, source = "Crash", raisedAt, language = "en", toldByPhone = new[] { toldByPhone.Id } };

        await platform.ComposeAsync("stop", "--timeout", "5", Services.Support);

        try
        {
            using var refused = await rider.PostAsJsonAsync(PlatformClient.InSupport("alerts"), alert, Token);
            refused.IsSuccessStatusCode.ShouldBeFalse();
        }
        finally
        {
            await platform.ComposeAsync("start", Services.Support);
        }

        JsonElement received = default;
        (await Eventually.IsTrueAsync(
            async () =>
            {
                using var answer = await rider.PostAsJsonAsync(PlatformClient.InSupport("alerts"), alert, Token);
                received = answer.IsSuccessStatusCode ? await answer.Content.ReadFromJsonAsync<JsonElement>(Token) : default;
                return answer.IsSuccessStatusCode;
            },
            Token,
            _limit)).ShouldBeTrue();
        received.GetProperty("isTeamThere").GetBoolean().ShouldBeFalse();
        received.GetProperty("raisedAt").GetDateTimeOffset().ShouldBe(raisedAt, TimeSpan.FromMilliseconds(1));
        (await Eventually.IsTrueAsync(
            async () => await CountMessagesAsync(rider, called.Number) == 1, Token, _limit)).ShouldBeTrue();
        (await CountMessagesAsync(rider, toldByPhone.Number)).ShouldBe(0);

        await PlatformClient.SendAsync(owner.Client, HttpMethod.Post, InTeam("duty/begin"), new { language = "en" });
        (await PlatformClient.SendAsync(owner.Client, HttpMethod.Get, InTeam("alerts"))).EnumerateArray()
            .ShouldContain(row => row.GetProperty("id").GetGuid() == id);
        await PlatformClient.SendAsync(owner.Client, HttpMethod.Post, InTeam("alerts/take"), new { id, takesOver = false });
        await PlatformClient.SendAsync(
            owner.Client, HttpMethod.Post, InTeam("alerts/call"), new { id, kind = "CalledContact", contactId = called.Id });
        await PlatformClient.SendAsync(
            owner.Client, HttpMethod.Post, InTeam("alerts/close"), new { id, result = "Helped", note = "Safe" });
        await PlatformClient.SendAsync(owner.Client, HttpMethod.Post, InTeam("duty/end"), new { });

        (await PlatformClient.SendAsync(rider, HttpMethod.Get, PlatformClient.InSupport($"alerts/{id}")))
            .GetProperty("state").GetString().ShouldBe("Closed");
    }

    private static string InTeam(string path) => PlatformClient.InSupport($"admin/{path}");

    internal static async Task<AgreedContact> AddContactAsync(DeployedPlatform platform, StaffPerson owner, HttpClient person)
    {
        var id = Guid.CreateVersion7();
        var number = PlatformClient.NewNumber();
        var digits = int.Parse(
            (await PlatformClient.ReadSettingAsync(owner.Client, CodeDigits)).GetProperty("value").GetString()!,
            CultureInfo.InvariantCulture);
        await PlatformClient.SendAsync(
            person, HttpMethod.Post, PlatformClient.InSupport("contacts"), new { id, name = "Mina", number, language = "en" });
        using var guest = platform.People.Open();
        var code = await PlatformClient.ReadCodeAsync(guest, number, digits, _inbox);
        await PlatformClient.SendAsync(person, HttpMethod.Post, PlatformClient.InSupport("contacts/agree"), new { id, code });
        return new AgreedContact(id, number);
    }

    private static async Task<int> CountMessagesAsync(HttpClient person, string number) =>
        (await PlatformClient.SendAsync(person, HttpMethod.Get, _inbox)).EnumerateArray()
            .Count(message => message.GetProperty("address").GetString() == number);
}
