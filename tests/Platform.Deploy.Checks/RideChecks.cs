using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Shouldly;

namespace Platform.Deploy.Checks;

public sealed class RideChecks(DeployedPlatform platform)
{
    private static readonly string[] _kinds = ["Bike"];

    [Fact]
    public async Task A_guest_sees_where_rides_are_offered_and_why_not()
    {
        var owner = await platform.OpenOwnerAsync();
        await AddAreaAsync(owner.Client);
        using var guest = platform.People.Open();

        var services = await guest.GetFromJsonAsync<JsonElement>(
            PlatformClient.InRides("services?latitude=10.05&longitude=10.05"), TestContext.Current.CancellationToken);

        services.GetArrayLength().ShouldBeGreaterThan(0);
        services[0].GetProperty("state").GetString().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task A_phone_sends_its_place_and_nobody_outside_learns_who_is_nearby()
    {
        using var rider = await platform.People.SignUpAsync(PlatformClient.NewNumber(), "Invented rider");
        await PlatformClient.SendAsync(rider, HttpMethod.Post, PlatformClient.InTracking("place"), new
        {
            place = new { latitude = 10.05, longitude = 10.05 },
            isStanding = true,
        });

        using var refused = await rider.PostAsJsonAsync(
            PlatformClient.InTracking("inside/riders-nearby"),
            new { latitude = 10.05, longitude = 10.05, reachMetres = 1000 },
            TestContext.Current.CancellationToken);

        refused.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    internal static async Task<Guid> AddAreaAsync(HttpClient client)
    {
        var id = Guid.NewGuid();
        await PlatformClient.SendAsync(client, HttpMethod.Post, PlatformClient.InRides("admin/ride-areas"), new
        {
            id,
            name = $"Invented area {id}",
            corners = new[]
            {
                new { latitude = 10.0, longitude = 10.0 },
                new { latitude = 10.0, longitude = 10.1 },
                new { latitude = 10.1, longitude = 10.1 },
                new { latitude = 10.1, longitude = 10.0 },
            },
            kinds = _kinds,
            reason = "Check",
        });
        return id;
    }
}
