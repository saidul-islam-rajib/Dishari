using System.Net;
using System.Net.Http.Json;
using Platform.Rides.Application.Trips;
using Platform.Rides.Contracts.Roads;
using Platform.Rides.Tests.Running;
using Platform.ServiceDefaults.Http;
using Platform.Testing;
using RideSteps = Platform.Rides.Tests.Running.Rides;

namespace Platform.Rides.Tests.Routes;

public sealed class TripRoadTests(Containers containers)
{
    private static readonly RoadPoint _from = new(10.06, 10.05);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Tracking_learns_the_pickup_and_the_road_of_an_accepted_trip()
    {
        await using var app = new RidesApp(containers);
        var (_, rider, trip) = await RideSteps.AcceptedAsync(app);

        var road = await AskAsync(app, trip.Id, PretendSignIn.AccountOf(rider));
        var toCustomer = await AskAsync(app, trip.Id, PretendSignIn.AccountOf(rider), new RoadPoint(10.055, 10.05));

        road!.Pickup.ShouldBe(new RoadPoint(Town.Pickup.Latitude, Town.Pickup.Longitude));
        (road.Road!.Line[0], road.Road.Line[^1]).ShouldBe((_from, road.Pickup));
        toCustomer!.Pickup.ShouldBe(road.Pickup);
        toCustomer.Road!.Metres.ShouldBeInRange(1, road.Road.Metres - 1);
    }

    [Fact]
    public async Task Without_a_way_the_pickup_is_still_told()
    {
        await using var app = new RidesApp(containers);
        var (_, rider, trip) = await RideSteps.AcceptedAsync(app);

        var road = await AskAsync(app, trip.Id, PretendSignIn.AccountOf(rider), new RoadPoint(60, 60));

        road!.Road.ShouldBeNull();
    }

    [Fact]
    public async Task Another_rider_an_unknown_and_a_started_trip_get_nothing()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RideSteps.AcceptedAsync(app);
        var riderId = PretendSignIn.AccountOf(rider);

        (await AskAsync(app, trip.Id, Guid.CreateVersion7())).ShouldBeNull();
        (await AskAsync(app, Guid.CreateVersion7(), riderId)).ShouldBeNull();
        await rider.DoAsync<RiderTrip>("/work/trip/arrive", new ArriveAtPickup(trip.Id, null));
        await RideSteps.DriveOffAsync(customer, rider, trip.Id);
        (await AskAsync(app, trip.Id, riderId)).ShouldBeNull();
    }

    [Fact]
    public async Task Tracking_learns_the_planned_way_only_while_the_ride_runs()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RideSteps.AcceptedAsync(app);
        var riderId = PretendSignIn.AccountOf(rider);
        (await AskRouteAsync(app, trip.Id, riderId)).ShouldBeNull();
        await rider.DoAsync<RiderTrip>("/work/trip/arrive", new ArriveAtPickup(trip.Id, null));
        await RideSteps.DriveOffAsync(customer, rider, trip.Id);

        var way = await AskRouteAsync(app, trip.Id, riderId);

        way!.Stops[0].ShouldBe(new RoadPoint(Town.Pickup.Latitude, Town.Pickup.Longitude));
        way.Stops.Count.ShouldBeGreaterThan(1);
        way.Road.Line.Count.ShouldBeGreaterThan(1);
        (await AskRouteAsync(app, trip.Id, Guid.CreateVersion7())).ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong")]
    public async Task Without_the_right_key_nobody_learns_a_pickup(string? key)
    {
        await using var app = new RidesApp(containers);
        var (_, rider, trip) = await RideSteps.AcceptedAsync(app);

        if (key is not null)
        {
            rider.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, key);
        }

        (await SendAsync(rider, new AskTripRoad(trip.Id, PretendSignIn.AccountOf(rider), _from, null))).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task An_impossible_place_is_refused()
    {
        await using var app = new RidesApp(containers);
        using var client = OpenInside(app);

        (await SendAsync(client, new AskTripRoad(Guid.CreateVersion7(), Guid.CreateVersion7(), new RoadPoint(91, 0), null))).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
        (await SendAsync(client, new AskTripRoad(Guid.CreateVersion7(), Guid.CreateVersion7(), _from, new RoadPoint(0, 181)))).StatusCode
            .ShouldBe(HttpStatusCode.BadRequest);
    }

    private static HttpClient OpenInside(RidesApp app)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, app.InsideKey);
        return client;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, AskTripRoad ask) =>
        client.PostAsJsonAsync($"{InsideCalls.Prefix}/{RoadPaths.ToCustomer}", ask, Token);

    private static async Task<TripRoute?> AskRouteAsync(RidesApp app, Guid tripId, Guid riderId)
    {
        using var client = OpenInside(app);
        using var answer = await client.PostAsJsonAsync($"{InsideCalls.Prefix}/{RoadPaths.OfRide}", new AskTripRoute(tripId, riderId), Token);
        return answer.StatusCode == HttpStatusCode.NotFound ? null : await answer.Content.ReadFromJsonAsync<TripRoute>(Token);
    }

    private static async Task<TripRoad?> AskAsync(RidesApp app, Guid tripId, Guid riderId, RoadPoint? to = null)
    {
        using var client = OpenInside(app);
        using var answer = await SendAsync(client, new AskTripRoad(tripId, riderId, _from, to));
        return answer.StatusCode == HttpStatusCode.NotFound ? null : await answer.Content.ReadFromJsonAsync<TripRoad>(Token);
    }
}
