using System.Globalization;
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
