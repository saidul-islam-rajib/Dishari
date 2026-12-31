using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Rides.Application;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Trips;
using Platform.Rides.Contracts.Events;
using Platform.Rides.Contracts.Trips;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Infrastructure.Offers;
using Platform.Rides.Tests.Running;
using Platform.ServiceDefaults.Http;
using Platform.Support.Contracts.Events;
using Platform.Testing;
using static Platform.Rides.Tests.Running.Rides;

namespace Platform.Rides.Tests.Trips;

public sealed class TripFactTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Support_reads_the_booked_and_the_real_end_for_both_people()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RidingAsync(app);
        (await AskAsync(app, trip.Id, PretendSignIn.AccountOf(customer))).ShouldSatisfyAllConditions(
            facts => facts!.State.ShouldBe("Riding"),
            facts => facts!.Left.ShouldBeNull(),
            facts => facts!.EndedAt.ShouldBeNull());
        await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null));

        var facts = (await AskAsync(app, trip.Id, PretendSignIn.AccountOf(customer)))!;

        (facts.IsRider, facts.OtherId, facts.TotalPaisa).ShouldBe((false, PretendSignIn.AccountOf(rider), trip.TotalPaisa));
        facts.Booked.Count.ShouldBe(2);
        (facts.Left!.Latitude, facts.LeftMetresAway, facts.EndReason).ShouldBe((Town.Goal.Latitude, 0, "Arrived"));
        facts.EndedAt.ShouldNotBeNull();
        facts.Price.Sum(part => part.Paisa).ShouldBe(trip.TotalPaisa);
        (await AskAsync(app, trip.Id, PretendSignIn.AccountOf(rider))).ShouldSatisfyAllConditions(
            other => other!.IsRider.ShouldBeTrue(),
            other => other!.OtherId.ShouldBe(PretendSignIn.AccountOf(customer)));
    }

    [Fact]
    public async Task Strangers_unknown_rides_and_other_keys_get_nothing()
    {
        await using var app = new RidesApp(containers);
        var (customer, _, trip) = await AcceptedAsync(app);
        var account = PretendSignIn.AccountOf(customer);

        (await AskAsync(app, trip.Id, Guid.NewGuid())).ShouldBeNull();
        (await AskAsync(app, trip.Id, Guid.Empty)).ShouldBeNull();
        (await AskAsync(app, Guid.NewGuid(), account)).ShouldBeNull();
        (await AskAsync(app, trip.Id, account, app.InsideKey)).ShouldBeNull();
        (await AskAsync(app, trip.Id, account, string.Empty)).ShouldBeNull();
        using var wrong = app.CreateClient();
        wrong.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, app.SupportKey);
        using var answer = await wrong.PostAsJsonAsync("/inside/trip-route", new { TripId = trip.Id, RiderId = account }, Token);
        answer.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_serious_complaint_keeps_the_two_people_apart()
    {
        await using var app = new RidesApp(containers);
        var (customer, rider, trip) = await RidingAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null));
        var account = PretendSignIn.AccountOf(customer);

        await HearAsync(app, trip.Id, account, false);
        await HearAsync(app, trip.Id, Guid.NewGuid(), true);
        await HearAsync(app, Guid.NewGuid(), account, true);
        (await ListAvoidedAsync(app, account)).ShouldBeEmpty();
        await HearAsync(app, trip.Id, account, true);
        await HearAsync(app, trip.Id, account, true);

        (await ListAvoidedAsync(app, account)).ShouldBe([PretendSignIn.AccountOf(rider)]);
        await customer.BookAsync();
        await LookAsync(app);
        (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
    }

    [Fact]
    public async Task The_customer_is_told_before_a_rider_films()
    {
        await using var app = new RidesApp(containers) { Heard = new HeardEvents() };
        var (customer, rider, trip) = await AcceptedAsync(app);
        (await customer.TryAsync($"{WorkPath}/film", new FilmTrip(trip.Id, true))).ShouldBe([TripErrorCodes.Unknown]);

        (await rider.DoAsync<RiderTrip>($"{WorkPath}/film", new FilmTrip(trip.Id, true))).IsFilmed.ShouldBeTrue();
        await rider.DoAsync<RiderTrip>($"{WorkPath}/film", new FilmTrip(trip.Id, true));

        (await SeeAsync(customer, trip.Id)).IsFilmed.ShouldBeTrue();
        app.Heard!.Of<TripFilmed>().ShouldHaveSingleItem().CustomerId.ShouldBe(PretendSignIn.AccountOf(customer));
        (await rider.DoAsync<RiderTrip>($"{WorkPath}/film", new FilmTrip(trip.Id, false))).IsFilmed.ShouldBeFalse();
        await Town.SetAsync(app, RideSettings.FilmsAreOn, "false");
        (await rider.TryAsync($"{WorkPath}/film", new FilmTrip(trip.Id, true))).ShouldBe([TripErrorCodes.NoFilms]);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        await DriveOffAsync(customer, rider, trip.Id);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip.Id, Town.Goal, null));
        (await rider.TryAsync($"{WorkPath}/film", new FilmTrip(trip.Id, false))).ShouldNotBeEmpty();
    }

    private static Task HearAsync(RidesApp app, Guid trip, Guid account, bool isSerious) =>
        app.HearAsync<ComplaintConsumer, RideComplaintMade>(
            new RideComplaintMade(Guid.CreateVersion7(), trip, account, isSerious, app.Clock.GetUtcNow()));

    private static Task<IReadOnlyList<Guid>> ListAvoidedAsync(RidesApp app, Guid account) =>
        app.UseAsync(services => services.GetRequiredService<IOfferStore>().ListAvoidedAsync(account, Token));

    private static async Task<TripFacts?> AskAsync(RidesApp app, Guid trip, Guid account, string? key = null)
    {
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Add(InsideCalls.KeyHeader, key ?? app.SupportKey);
        using var answer = await client.PostAsJsonAsync($"{InsideCalls.Prefix}/{TripFactPaths.OfTrip}", new AskTripFacts(trip, account), Token);
        return answer.StatusCode == HttpStatusCode.NotFound ? null : await answer.Content.ReadFromJsonAsync<TripFacts>(Token);
    }
}
