using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Dangers;
using Platform.Identity.Contracts.Events;
using Platform.Rides.Application.Offers;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Offers;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Infrastructure.OwnParts;
using Platform.Rides.Infrastructure.Persistence;
using Platform.Rides.Infrastructure.Trips;
using Platform.Rides.Tests.Running;
using Platform.Testing;

namespace Platform.Rides.Tests.Offers;

public sealed class OfferTests(Containers containers)
{
    private const string OfferPath = "/work/offer";
    private const string Trips = "/trips";

    private static readonly Place _near = new(10.051, 10.05);
    private static readonly Place _farther = new(10.06, 10.05);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_nearest_free_rider_gets_the_offer_and_the_trip()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (far, _) = await AddRiderAsync(app, _farther);
        var (rider, account) = await AddRiderAsync(app, _near);
        var trip = await customer.BookAsync();

        await LookAsync(app);

        (await far.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
        var offer = (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldNotBeNull();
        (offer.PickupArea, offer.GoalArea).ShouldBe((new Place(10.05, 10.05), new Place(10.07, 10.08)));
        offer.EarnPaisa.ShouldBe(offer.TotalPaisa - offer.FeePaisa);
        offer.TotalPaisa.ShouldBe(trip.TotalPaisa);
        offer.MetresToPickup.ShouldBeGreaterThan(100);
        (offer.IsChosen, offer.IsOnTheWayHome, offer.Notices.Count).ShouldBe((false, false, 0));

        (await rider.DoAsync<TripAnswer>(OfferPath, new AnswerOffer(offer.Id, true))).TripId.ShouldBe(trip.Id);
        (await rider.DoAsync<TripAnswer>(OfferPath, new AnswerOffer(offer.Id, true))).TripId.ShouldBe(trip.Id);
        var accepted = await customer.SeeAsync<CustomerTrip>($"{Trips}/{trip.Id}");
        (accepted.State, accepted.RiderId).ShouldBe((TripState.Accepted, account));
        accepted.Code.ShouldNotBeNullOrEmpty();
        accepted.ExpectedAt.ShouldNotBeNull();
        (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
    }

    [Fact]
    public async Task Before_a_rider_accepts_the_customer_sees_no_code_and_no_rider()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var trip = await customer.BookAsync();
        (trip.Code, trip.RiderId, trip.ExpectedAt).ShouldBe((null, null, null));
    }

    [Fact]
    public async Task Twenty_answers_at_once_give_the_trip_to_one_rider()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (first, firstAccount) = await AddRiderAsync(app, _near);
        var trip = await customer.BookAsync();
        await LookAsync(app);
        var late = (await first.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        app.Clock.Move(TimeSpan.FromSeconds(16));
        await first.DoAsync<OwnWork>("/work/still-online", new StayOnline());
        var (second, secondAccount) = await AddRiderAsync(app, _farther);
        await LookAsync(app);
        var current = (await second.SeeAsync<OfferAnswer>(OfferPath)).Offer!;

        var answers = await Task.WhenAll(Enumerable.Range(0, 20).Select(index => index % 2 == 0
            ? first.TryAsync(OfferPath, new AnswerOffer(late.Id, true))
            : second.TryAsync(OfferPath, new AnswerOffer(current.Id, true))));

        answers.Count(codes => codes.Contains(OfferErrorCodes.Gone)).ShouldBe(10);
        (await customer.SeeAsync<CustomerTrip>($"{Trips}/{trip.Id}")).RiderId.ShouldBe(secondAccount);
        firstAccount.ShouldNotBe(secondAccount);
    }

    [Fact]
    public async Task Many_searches_at_once_make_one_offer_for_each_trip_and_each_rider()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        using var other = app.SignInCustomer(out _);
        await AddRiderAsync(app, _near);
        await customer.BookAsync();
        await other.BookAsync();

        await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => LookAsync(app)));

        (await ListOffersAsync(app)).ShouldHaveSingleItem().State.ShouldBe(OfferState.Waiting);
    }

    [Fact]
    public async Task Silence_and_a_no_pass_the_trip_to_the_next_rider()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (first, _) = await AddRiderAsync(app, _near);
        var (second, _) = await AddRiderAsync(app, _farther);
        await customer.BookAsync();

        await LookAsync(app);
        var offer = (await first.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        app.Clock.Move(TimeSpan.FromSeconds(16));
        (await first.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
        (await first.TryAsync(OfferPath, new AnswerOffer(offer.Id, true))).ShouldBe([OfferErrorCodes.Gone]);
        await LookAsync(app);
        var next = (await second.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        (await second.DoAsync<TripAnswer>(OfferPath, new AnswerOffer(next.Id, false))).TripId.ShouldBeNull();
        await LookAsync(app);

        (await second.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
        (await first.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
        (await ListOffersAsync(app)).Select(one => one.State).ShouldBe([OfferState.Silent, OfferState.Refused]);
    }

    [Fact]
    public async Task A_strangers_offer_is_not_answered()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, _near);
        await customer.BookAsync();
        await LookAsync(app);
        var offer = (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer!;

        (await customer.TryAsync(OfferPath, new AnswerOffer(offer.Id, true))).ShouldBe([OfferErrorCodes.Gone]);
        (await customer.TryAsync(OfferPath, new AnswerOffer(Guid.NewGuid(), true))).ShouldBe([OfferErrorCodes.Gone]);
    }

    [Fact]
    public async Task Nobody_nearby_ends_the_search_without_a_charge()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var trip = await customer.BookAsync();
        await LookAsync(app);
        (await customer.SeeAsync<CustomerTrip>($"{Trips}/{trip.Id}")).State.ShouldBe(TripState.Searching);

        app.Clock.Move(TimeSpan.FromSeconds(61));
        await LookAsync(app);

        (await customer.SeeAsync<CustomerTrip>($"{Trips}/{trip.Id}")).State.ShouldBe(TripState.NotFound);
        (await customer.TryAsync($"{Trips}/any-rider", new TakeAnyRider(trip.Id))).ShouldBe([TripErrorCodes.StateChanged]);
    }

    [Fact]
    public async Task A_moving_bike_an_offline_rider_and_a_far_one_are_not_asked()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (_, moving) = await AddRiderAsync(app, _near);
        app.Nearby.Put(moving, _near, isStanding: false);
        var (offline, _) = await AddRiderAsync(app, _near);
        await offline.DoAsync<OwnWork>("/work/offline", new GoOffline());
        await AddRiderAsync(app, new Place(10.09, 10.05));
        await AddRiderAsync(app, _near, vehicle: "Car");
        app.Nearby.Put(Guid.NewGuid(), _near);
        await customer.BookAsync();

        await LookAsync(app);

        (await ListOffersAsync(app)).ShouldBeEmpty();
        app.Nearby.Put(moving, _near);
        await LookAsync(app);
        (await ListOffersAsync(app)).ShouldHaveSingleItem().RiderId.ShouldBe(moving);
    }

    [Fact]
    public async Task A_chosen_rider_is_asked_alone_first_and_their_absence_is_told()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (near, _) = await AddRiderAsync(app, _near);
        var (chosen, chosenAccount) = await AddRiderAsync(app, _farther);
        var trip = await BookAsync(customer, new TripWishes { RiderId = chosenAccount });

        await LookAsync(app);
        var offer = (await chosen.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        offer.IsChosen.ShouldBeTrue();
        await chosen.DoAsync<TripAnswer>(OfferPath, new AnswerOffer(offer.Id, false));
        await LookAsync(app);

        (await near.SeeAsync<OfferAnswer>(OfferPath)).Offer!.IsChosen.ShouldBeFalse();
        (await customer.SeeAsync<CustomerTrip>($"{Trips}/{trip.Id}")).Hints.ShouldBe([SearchHint.ChosenRiderGone]);
    }

    [Fact]
    public async Task Only_a_woman_rider_is_asked_until_the_customer_takes_any()
    {
        await using var app = new RidesApp(containers);
        using var customer = app.SignInCustomer(out var account);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        await app.HearAsync<PersonConsumer, PersonChecked>(new PersonChecked(account, true, true, 1));
        var (man, _) = await AddRiderAsync(app, _near, isWoman: false);
        var trip = await BookAsync(customer, new TripWishes { WantsWoman = true });

        await LookAsync(app);
        (await man.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
        (await customer.SeeAsync<CustomerTrip>($"{Trips}/{trip.Id}")).Hints.ShouldBe([SearchHint.NoWomanNearby]);

        (await customer.DoAsync<CustomerTrip>($"{Trips}/any-rider", new TakeAnyRider(trip.Id))).Hints.ShouldBeEmpty();
        await LookAsync(app);
        (await man.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_rider_who_drives_only_women_is_asked_only_for_a_checked_woman()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, _near, isWoman: true);
        await rider.DoAsync<OwnWork>("/work/choices", new ChooseWork(true, true, true));
        await customer.BookAsync();
        await LookAsync(app);
        (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();

        using var woman = app.SignInCustomer(out var account);
        await app.HearAsync<PersonConsumer, PersonChecked>(new PersonChecked(account, true, true, 1));
        await woman.BookAsync();
        await LookAsync(app);
        (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldNotBeNull();
    }

    [Fact]
    public async Task Two_people_who_never_want_each_other_again_are_not_matched()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, riderAccount) = await AddRiderAsync(app, _near);
        var trip = await customer.BookAsync();
        (await rider.TryAsync($"{Trips}/avoid", new AvoidPerson(trip.Id, true))).ShouldBe([TripErrorCodes.Unknown]);
        await AcceptAsync(app, rider);

        (await customer.TryAsync($"{Trips}/avoid", new AvoidPerson(trip.Id, true))).ShouldBeEmpty();
        (await customer.TryAsync($"{Trips}/avoid", new AvoidPerson(trip.Id, true))).ShouldBeEmpty();
        await FinishAsync(app, trip.Id);
        await customer.BookAsync();
        await LookAsync(app);
        (await ListOffersAsync(app)).Count.ShouldBe(1);

        (await customer.TryAsync($"{Trips}/avoid", new AvoidPerson(trip.Id, false))).ShouldBeEmpty();
        await LookAsync(app);
        (await ListOffersAsync(app)).Count(offer => offer.RiderId == riderAccount).ShouldBe(2);
    }

    [Fact]
    public async Task A_stopped_search_takes_the_offer_back_and_frees_the_rider()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, _near);
        var trip = await customer.BookAsync();
        await LookAsync(app);
        var offer = (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer!;

        await customer.DoAsync<CustomerTrip>($"{Trips}/stop-search", new StopSearch(trip.Id));

        (await rider.TryAsync(OfferPath, new AnswerOffer(offer.Id, true))).ShouldBe([OfferErrorCodes.Gone]);
        await customer.BookAsync();
        await LookAsync(app);
        (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldNotBeNull();
    }

    [Fact]
    public async Task A_rider_who_was_stopped_meanwhile_cannot_accept()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, account) = await AddRiderAsync(app, _near);
        await customer.BookAsync();
        await LookAsync(app);
        var offer = (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        await app.LearnRiderAsync(account, mayRide: false);

        (await rider.TryAsync(OfferPath, new AnswerOffer(offer.Id, true))).ShouldBe([OfferErrorCodes.Gone]);
    }

    [Fact]
    public async Task A_closed_account_ends_its_search_and_takes_back_its_offers()
    {
        await using var app = new RidesApp(containers);
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        using var customer = app.SignInCustomer(out var account);
        var (rider, riderAccount) = await AddRiderAsync(app, _near);
        await customer.BookAsync();
        await LookAsync(app);

        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(account, app.Clock.GetUtcNow()));

        (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer.ShouldBeNull();
        (await ListOffersAsync(app)).ShouldHaveSingleItem().State.ShouldBe(OfferState.Withdrawn);
        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(riderAccount, app.Clock.GetUtcNow()));
        (await ListOffersAsync(app)).ShouldBeEmpty();
    }

    [Fact]
    public async Task An_open_phone_is_told_about_an_offer_at_once()
    {
        await using var app = new RidesApp(containers);
        using var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, _near);
        using var answer = await rider.GetAsync("/changes", HttpCompletionOption.ResponseHeadersRead, Token);
        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        answer.Content.Headers.ContentType!.MediaType.ShouldBe("text/event-stream");
        using var lines = new StreamReader(await answer.Content.ReadAsStreamAsync(Token));
        await ReadUntilAsync(lines, "alive");
        await customer.BookAsync();

        await LookAsync(app);

        await ReadUntilAsync(lines, "changed");
        using var stranger = app.CreateClient();
        (await stranger.GetAsync("/changes", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task ReadUntilAsync(StreamReader lines, string word)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Token);
        limit.CancelAfter(TimeSpan.FromSeconds(20));
        string? line;

        do
        {
            line = await lines.ReadLineAsync(limit.Token);
        }
        while (line?.Contains(word, StringComparison.Ordinal) == false);

        line.ShouldNotBeNull();
    }

    private static async Task<HttpClient> StartAsync(RidesApp app)
    {
        using var team = app.SignInTeam();
        await Town.OpenAsync(app, team);
        return app.SignInCustomer(out _);
    }

    private static async Task<(HttpClient Client, Guid Account)> AddRiderAsync(
        RidesApp app, Place place, bool? isWoman = null, string vehicle = "Motorbike")
    {
        var client = app.SignInWithAccount(out var account);
        await app.LearnRiderAsync(account, isWoman: isWoman, vehicle: vehicle);
        await client.DoAsync<OwnWork>("/work/online", new GoOnline());
        app.Nearby.Put(account, place);
        return (client, account);
    }

    private static async Task<CustomerTrip> BookAsync(HttpClient customer, TripWishes wishes) =>
        await customer.DoAsync<CustomerTrip>(Trips, Customers.Book(await customer.AskAsync()) with { Wishes = wishes });

    private static async Task AcceptAsync(RidesApp app, HttpClient rider)
    {
        await LookAsync(app);
        var offer = (await rider.SeeAsync<OfferAnswer>(OfferPath)).Offer!;
        await rider.DoAsync<TripAnswer>(OfferPath, new AnswerOffer(offer.Id, true));
    }

    private static Task<bool> FinishAsync(RidesApp app, Guid trip) => app.UseAsync(async services =>
        await services.GetRequiredService<RidesContext>().Database.ExecuteSqlAsync(
            $"update trips set state = 'Finished' where id = {trip}", Token) == 1);

    private static Task<bool> LookAsync(RidesApp app) => app.UseAsync(async services =>
    {
        await services.GetRequiredService<RiderSearch>().LookAsync(Token);
        return true;
    });

    private static Task<List<Offer>> ListOffersAsync(RidesApp app) => app.UseAsync(services =>
        services.GetRequiredService<RidesContext>().Set<Offer>().AsNoTracking().OrderBy(offer => offer.SentAt).ToListAsync(Token));
}
