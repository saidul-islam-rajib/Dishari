using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Dangers;
using Platform.Persistence;
using Platform.Testing;
using Platform.Tracking.Application.Meetings;
using Platform.Tracking.Application.Places;
using Platform.Tracking.Domain.Meetings;
using Platform.Tracking.Infrastructure.Meetings;
using Platform.Tracking.Infrastructure.Persistence;
using Platform.Tracking.Tests.Running;

namespace Platform.Tracking.Tests.Meetings;

public sealed class MeetingTests(Containers containers)
{
    private const string Send = "/trips/place";
    private static readonly Place _pickup = new(23, 90);
    private static readonly Place _near = new(23.001, 90);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task From_the_accept_both_see_each_other()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);

        (await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_near))).ShouldBe(new LiveTrip(MeetingState.Coming, MeetingSide.Rider, null));
        var customer = await ride.Customer.DoAsync<LiveTrip>(Send, ride.At(_pickup, true));
        var rider = await ReadAsync(ride.Rider, ride.TripId);

        customer.You.ShouldBe(MeetingSide.Customer);
        customer.Other!.Place.ShouldBe(_near);
        customer.Other.IsFresh.ShouldBeTrue();
        rider.Other!.Place.ShouldBe(_pickup);
        rider.Other.IsStanding.ShouldBeTrue();
    }

    [Fact]
    public async Task Strangers_and_guests_see_and_send_nothing()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_near));
        using var stranger = app.SignIn();
        using var guest = app.CreateClient();

        (await stranger.GetAsync(LiveOf(ride.TripId), Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await guest.GetAsync(LiveOf(ride.TripId), Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await stranger.TryAsync(Send, ride.At(_near))).ShouldBe([MeetingErrorCodes.Unknown]);
        (await stranger.TryAsync($"{Send}/stop", new StopTripPlace(ride.TripId))).ShouldBe([MeetingErrorCodes.Unknown]);
        (await ride.Rider.GetAsync(LiveOf(Guid.CreateVersion7()), Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_rider_who_left_loses_the_customer_at_once_and_the_new_one_starts_fresh()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await ride.Customer.DoAsync<LiveTrip>(Send, ride.At(_pickup));
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_near));

        await ride.LoseAsync(1);

        (await ride.Rider.GetAsync(LiveOf(ride.TripId), Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(ride.Customer, ride.TripId)).ShouldBe(new LiveTrip(MeetingState.Searching, MeetingSide.Customer, null));
        (await ride.Customer.TryAsync(Send, ride.At(_pickup))).ShouldBe([MeetingErrorCodes.PlaceNotNeeded]);

        using var next = app.CreateClient();
        var nextId = app.SignedIn.Add(next);
        await ride.AcceptAsync(2, nextId);
        await ride.AcceptAsync(0);

        (await ReadAsync(next, ride.TripId)).ShouldBe(new LiveTrip(MeetingState.Coming, MeetingSide.Rider, null));
        (await ride.Rider.GetAsync(LiveOf(ride.TripId), Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ReadAsync(ride.Customer, ride.TripId)).Other.ShouldBeNull();
    }

    [Fact]
    public async Task News_in_the_wrong_order_never_brings_an_old_rider_back()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app, isAccepted: false);

        await ride.LoseAsync(1);
        await ride.AcceptAsync(0);

        (await ride.Rider.GetAsync(LiveOf(ride.TripId), Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task After_the_start_the_customer_is_hidden_and_the_rider_still_shown()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await ride.Customer.DoAsync<LiveTrip>(Send, ride.At(_pickup));
        await ride.StartAsync(1);

        (await ride.Customer.TryAsync(Send, ride.At(_pickup))).ShouldBe([MeetingErrorCodes.PlaceNotNeeded]);
        (await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_near))).ShouldBe(new LiveTrip(MeetingState.Riding, MeetingSide.Rider, null));
        (await ReadAsync(ride.Customer, ride.TripId)).Other!.Place.ShouldBe(_near);
        (await app.UseAsync(services => services.GetRequiredService<ITrackBook>().FindAsync(ride.TripId, ride.CustomerId, Token)))
            .ShouldBe(new FoundTrack(true, null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_end_of_a_ride_ends_everything_even_when_a_phone_goes_on(bool isFinished)
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_near));

        await (isFinished
            ? ride.FinishAsync(1)
            : ride.CancelAsync(1));
        await ride.AcceptAsync(2);

        (await ride.Rider.TryAsync(Send, ride.At(_near))).ShouldBe([MeetingErrorCodes.Unknown]);
        (await ride.Customer.GetAsync(LiveOf(ride.TripId), Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await app.UseAsync(services => services.GetRequiredService<ITrackBook>().FindAsync(ride.TripId, ride.RiderId, Token)))
            .ShouldBe(new FoundTrack(true, null));
    }

    [Fact]
    public async Task A_late_place_is_ignored_and_an_old_one_is_shown_as_old()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_near));
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_pickup, secondsAgo: 20));

        app.Clock.Move(TimeSpan.FromSeconds(31));
        var seen = (await ReadAsync(ride.Customer, ride.TripId)).Other!;

        seen.Place.ShouldBe(_near);
        seen.IsFresh.ShouldBeFalse();
    }

    [Fact]
    public async Task A_phone_with_a_fast_clock_can_not_block_its_next_places()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_pickup, secondsAgo: -3600));
        app.Clock.Move(TimeSpan.FromSeconds(10));
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_near));

        (await ReadAsync(ride.Customer, ride.TripId)).Other!.Place.ShouldBe(_near);
    }

    [Fact]
    public async Task A_GPS_jump_is_not_shown()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(_near));
        app.Clock.Move(TimeSpan.FromSeconds(5));
        await ride.Rider.DoAsync<LiveTrip>(Send, ride.At(new Place(23.1, 90)));

        (await ReadAsync(ride.Customer, ride.TripId)).Other!.Place.ShouldBe(_near);
    }

    [Fact]
    public async Task A_customer_can_stop_showing_the_place()
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);
        await ride.Customer.DoAsync<LiveTrip>(Send, ride.At(_pickup));

        (await ride.Customer.TryAsync($"{Send}/stop", new StopTripPlace(ride.TripId))).ShouldBeEmpty();

        (await ReadAsync(ride.Rider, ride.TripId)).ShouldBe(new LiveTrip(MeetingState.Coming, MeetingSide.Rider, null));
    }

    [Theory]
    [InlineData(91, 5)]
    [InlineData(23, -1)]
    public async Task An_impossible_place_is_refused(double latitude, double accuracy)
    {
        await using var app = new TrackingApp(containers);
        using var ride = await Pair.MeetAsync(app);

        (await ride.Rider.TryAsync(Send, ride.At(new Place(latitude, 90)) with { AccuracyMetres = accuracy })).ShouldBe([RequestErrorCodes.OutOfRange]);
    }

    [Fact]
    public async Task A_lost_book_of_places_is_said_openly()
    {
        await using var app = new TrackingApp(containers) { Places = "localhost:1,abortConnect=false" };
        using var ride = await Pair.MeetAsync(app);

        (await ride.Rider.TryAsync(Send, ride.At(_near))).ShouldBe([PlaceErrorCodes.NotKept]);
        (await ride.Rider.TryAsync($"{Send}/stop", new StopTripPlace(ride.TripId))).ShouldBe([PlaceErrorCodes.NotKept]);
        (await ride.Customer.GetAsync(LiveOf(ride.TripId), Token)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Old_rides_and_deleted_people_are_forgotten()
    {
        await using var app = new TrackingApp(containers);
        using var gone = await Pair.MeetAsync(app);
        using var old = await Pair.MeetAsync(app);

        await gone.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(gone.RiderId, app.Clock.GetUtcNow()));
        (await CountAsync(app)).ShouldBe(1);

        app.Clock.Move(TimeSpan.FromDays(8));
        await app.UseAsync(async services =>
        {
            foreach (var cleaner in services.GetServices<ICleaner>())
            {
                await cleaner.CleanAsync(Token);
            }

            return true;
        });
        (await CountAsync(app)).ShouldBe(0);
    }

    private static Task<int> CountAsync(TrackingApp app) =>
        app.UseAsync(services => services.GetRequiredService<TrackingContext>().Set<Meeting>().CountAsync(Token));

    private static string LiveOf(Guid tripId) => $"/trips/{tripId}/live";

    private static Task<LiveTrip> ReadAsync(HttpClient client, Guid tripId) => client.SeeAsync<LiveTrip>(LiveOf(tripId));
}
