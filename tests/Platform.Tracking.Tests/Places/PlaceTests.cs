using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.AccountsDecisions.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.ServiceDefaults.Http;
using Platform.Settings;
using Platform.Testing;
using Platform.Tracking.Application;
using Platform.Tracking.Application.Places;
using Platform.Tracking.Contracts.Nearby;
using Platform.Tracking.Tests.Running;

namespace Platform.Tracking.Tests.Places;

public sealed class PlaceTests(Containers containers)
{
    private const string Path = "/place";
    private const string Inside = "/inside/riders-nearby";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_nearest_riders_in_reach_come_first_with_their_exact_place()
    {
        await using var app = new TrackingApp(containers);
        var middle = new Place(20.1, 20.1);
        var far = await SendAsync(app, new Place(20.105, 20.1), false);
        var near = await SendAsync(app, new Place(20.101234, 20.1), true);
        await SendAsync(app, new Place(20.2, 20.1), true);

        var found = await FindAsync(app, middle, 1000);

        found.ShouldBe([new RiderNearby(near, 20.101234, 20.1, true), new RiderNearby(far, 20.105, 20.1, false)]);
    }

    [Fact]
    public async Task Only_the_newest_place_of_a_phone_counts()
    {
        await using var app = new TrackingApp(containers);
        using var phone = app.CreateClient();
        app.SignedIn.Add(phone);
        await phone.TryAsync(Path, new SendPlace(new Place(21, 21), true));
        await phone.TryAsync(Path, new SendPlace(new Place(21.5, 21.5), true));

        (await FindAsync(app, new Place(21, 21), 1000)).ShouldBeEmpty();
        (await FindAsync(app, new Place(21.5, 21.5), 1000)).Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_place_is_gone_after_some_seconds_and_at_once_when_the_phone_stops()
    {
        await using var app = new TrackingApp(containers);
        await app.UseAsync(async services =>
        {
            await services.GetRequiredService<IKnownSettings>().KeepAsync(
                new SettingValueChanged("tracking", TrackingSettings.FreshSeconds, "5", 2), Token);
            return true;
        });
        using var phone = app.CreateClient();
        app.SignedIn.Add(phone);
        var place = new Place(22, 22);
        (await phone.TryAsync(Path, new SendPlace(place, true))).ShouldBeEmpty();
        (await FindAsync(app, place, 1000)).Count.ShouldBe(1);
        (await phone.PostAsync($"{Path}/stop", null, Token)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await FindAsync(app, place, 1000)).ShouldBeEmpty();

        await phone.TryAsync(Path, new SendPlace(place, true));
        await Task.Delay(TimeSpan.FromSeconds(6), Token);
        (await FindAsync(app, place, 1000)).ShouldBeEmpty();
    }

    [Fact]
    public async Task An_impossible_place_and_a_stranger_are_refused()
    {
        await using var app = new TrackingApp(containers);
        using var phone = app.SignIn();
        using var stranger = app.CreateClient();

        (await phone.TryAsync(Path, new SendPlace(new Place(91, 10), true))).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await phone.PostAsJsonAsync(Path, new { isStanding = true }, Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await stranger.TryAsync(Path, new SendPlace(new Place(10, 10), true))).ShouldBe([RequestErrorCodes.SignInRequired]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("wrong")]
    public async Task Without_the_right_key_nobody_learns_who_is_nearby(string? key)
    {
        await using var app = new TrackingApp(containers);
        using var client = app.SignIn();

        if (key is not null)
        {
            client.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, key);
        }

        (await client.PostAsJsonAsync(Inside, new AskRidersNearby(10, 10, 100), Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_lost_book_of_places_is_said_openly()
    {
        await using var app = new TrackingApp(containers) { Places = "localhost:1,abortConnect=false" };
        using var phone = app.SignIn();

        (await phone.TryAsync(Path, new SendPlace(new Place(10, 10), true))).ShouldBe([PlaceErrorCodes.NotKept]);
        (await phone.PostAsync($"{Path}/stop", null, Token)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        using var inside = SignInInside(app);
        (await inside.PostAsJsonAsync(Inside, new AskRidersNearby(10, 10, 100), Token)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    private static async Task<Guid> SendAsync(TrackingApp app, Place place, bool isStanding)
    {
        using var phone = app.CreateClient();
        var account = app.SignedIn.Add(phone);
        (await phone.TryAsync(Path, new SendPlace(place, isStanding))).ShouldBeEmpty();
        return account;
    }

    private static HttpClient SignInInside(TrackingApp app)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, app.InsideKey);
        return client;
    }

    private static async Task<IReadOnlyList<RiderNearby>> FindAsync(TrackingApp app, Place place, int reach)
    {
        using var client = SignInInside(app);
        using var answer = await client.PostAsJsonAsync(Inside, new AskRidersNearby(place.Latitude, place.Longitude, reach), Token);
        return (await answer.Content.ReadFromJsonAsync<IReadOnlyList<RiderNearby>>(Token))!;
    }
}
