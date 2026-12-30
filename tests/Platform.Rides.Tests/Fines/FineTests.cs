using Microsoft.Extensions.DependencyInjection;
using Platform.Accounts.Contracts.Events;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Contracts.Events;
using Platform.Rides.Application;
using Platform.Rides.Application.Access;
using Platform.Rides.Application.Cancelling;
using Platform.Rides.Application.Fines;
using Platform.Rides.Application.Prices;
using Platform.Rides.Application.Trips;
using Platform.Rides.Application.Work;
using Platform.Rides.Domain.Cancelling;
using Platform.Rides.Domain.Fines;
using Platform.Rides.Domain.Trips;
using Platform.Rides.Infrastructure.Fines;
using Platform.Rides.Infrastructure.OwnParts;
using Platform.Rides.Tests.Running;
using Platform.Testing;
using static Platform.Rides.Tests.Running.Rides;

namespace Platform.Rides.Tests.Fines;

public sealed class FineTests(Containers containers)
{
    private const string Own = "/fines";
    private const string Team = "/admin/fines";
    private const string Cancels = "/admin/ride-cancels";
    private const string Pauses = "/admin/ride-pauses";
    private const long Fine = 2000;

    [Fact]
    public async Task The_next_ride_carries_the_fine_once_and_the_first_rider_gets_it()
    {
        await using var app = Open();
        var (customer, rider, trip, travelled) = await BeginAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        var fine = await CancelAsync(app, customer, trip.Id);

        var quote = await customer.AskAsync();
        quote.Fines.ShouldHaveSingleItem().ShouldBe(new CarriedPart(fine, Fine));
        quote.Choices[0].ToPayPaisa.ShouldBe(quote.Choices[0].TotalPaisa + Fine);
        var next = await customer.DoAsync<CustomerTrip>(TripPath, Customers.Book(quote));
        (next.TotalPaisa, next.ToPayPaisa).ShouldBe((quote.Choices[0].TotalPaisa, quote.Choices[0].ToPayPaisa));
        (await customer.AskAsync()).Fines.ShouldBeEmpty();
        var done = await FinishAsync(app, customer, rider, next.Id);

        (done.TotalPaisa, done.CollectPaisa, done.ToPayPaisa).ShouldBe((next.TotalPaisa, Fine, next.ToPayPaisa));
        var order = app.Heard!.Of<OrderFinished>().ShouldHaveSingleItem();
        order.Fines.ShouldHaveSingleItem().ShouldBe(new CollectedFine(fine, Fine, travelled, Fine));
        (order.OrderId, order.IsCash, order.Parts).ShouldBe((next.Id, true, new OrderParts(next.TotalPaisa, 0, done.FeePaisa, 0, 0)));
        (await ReadAsync(customer)).Fines.ShouldHaveSingleItem().State.ShouldBe(FineState.Taken);
        (await customer.AskAsync()).Fines.ShouldBeEmpty();
        app.Heard.Of<EarnerFined>().ShouldBeEmpty();
    }

    [Fact]
    public async Task A_rider_who_had_not_started_gets_no_share()
    {
        await using var app = Open();
        var (customer, rider, trip, _) = await BeginAsync(app);
        await CancelAsync(app, customer, trip.Id);

        await FinishAsync(app, customer, rider, (await customer.BookAsync()).Id);

        var fine = app.Heard!.Of<OrderFinished>().ShouldHaveSingleItem().Fines.ShouldHaveSingleItem();
        (fine.GoesTo, fine.SharePaisa).ShouldBe((null, 0));
    }

    [Fact]
    public async Task A_cancelled_next_ride_gives_the_fine_back_to_the_list()
    {
        await using var app = Open();
        var (customer, _, trip, _) = await BeginAsync(app);
        await CancelAsync(app, customer, trip.Id);
        var next = await customer.BookAsync();
        await customer.DoAsync<CustomerTrip>($"{TripPath}/stop-search", new StopSearch(next.Id));

        (await ReadAsync(customer)).Fines.ShouldHaveSingleItem().State.ShouldBe(FineState.Open);
        (await customer.AskAsync()).Fines.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Two_rides_booked_at_once_carry_the_fine_once()
    {
        await using var app = Open();
        var (customer, _, trip, _) = await BeginAsync(app);
        await CancelAsync(app, customer, trip.Id);
        var one = Customers.Book(await customer.AskAsync());
        var other = Customers.Book(await customer.AskAsync()) with { Traveller = new OtherTraveller("Invented", "01712345678") };

        var trips = await Task.WhenAll(customer.DoAsync<CustomerTrip>(TripPath, one), customer.DoAsync<CustomerTrip>(TripPath, other));

        trips.Sum(next => next.Fines.Count).ShouldBe(1);
    }

    [Fact]
    public async Task A_fine_that_was_not_shown_waits_for_a_later_ride()
    {
        await using var app = Open();
        var (customer, _, trip, _) = await BeginAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(4));
        var quote = await customer.AskAsync();
        await SendAsync(customer, trip.Id, await AskAsync(customer, trip.Id, CancelReason.ChangedMind));

        (await customer.DoAsync<CustomerTrip>(TripPath, Customers.Book(quote))).Fines.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_old_fine_keeps_its_amount()
    {
        await using var app = Open();
        var (customer, _, trip, _) = await BeginAsync(app);
        await CancelAsync(app, customer, trip.Id);
        await Town.SetAsync(app, RideSettings.FinePaisa, "3000");

        (await customer.AskAsync()).Fines.ShouldHaveSingleItem().Paisa.ShouldBe(Fine);
    }

    [Fact]
    public async Task Above_the_highest_total_a_cancel_adds_no_money()
    {
        await using var app = Open();
        await Town.SetAsync(app, RideSettings.HighestFinesPaisa, "2000");
        var (customer, rider, trip, _) = await BeginAsync(app);
        await CancelAsync(app, customer, trip.Id);
        var next = await customer.BookAsync();
        await AcceptAsync(app, rider);
        app.Clock.Move(TimeSpan.FromMinutes(4));

        var shown = await AskAsync(customer, next.Id, CancelReason.ChangedMind);
        await SendAsync(customer, next.Id, shown);

        (shown.Cause, shown.FinePaisa).ShouldBe((FineCause.OwnChoice, 0));
        var fine = (await ReadAsync(customer)).Fines.ShouldHaveSingleItem();
        (fine.Paisa, fine.State).ShouldBe((Fine, FineState.Open));
    }

    [Fact]
    public async Task A_riders_fine_gives_the_customer_money_off_in_advance_up_to_the_limit()
    {
        await using var app = Open();
        await Town.SetAsync(app, RideSettings.AdvancesAMonth, "1");
        var (customer, rider, trip, account) = await BeginAsync(app);
        var first = await CancelAsync(app, rider, trip.Id);
        var (second, secondAccount) = await AddRiderAsync(app, Farther);
        await AcceptAsync(app, second);
        var last = await CancelAsync(app, second, trip.Id);
        await customer.DoAsync<CustomerTrip>($"{TripPath}/stop-search", new StopSearch(trip.Id));

        app.Heard!.Of<EarnerFined>().Select(fined => (fined.FineId, fined.EarnerId, fined.Paisa))
            .ShouldBe([(first, account, Fine), (last, secondAccount, Fine)]);
        (await ReadAsync(customer)).Credits.Select(credit => credit.State).ShouldBe([CreditState.Open, CreditState.Waiting]);
        await app.HearAsync<FineTakenConsumer, EarnerFineTaken>(new EarnerFineTaken(last, secondAccount, Fine, app.Clock.GetUtcNow()));
        (await ReadAsync(customer)).Credits.ShouldAllBe(credit => credit.State == CreditState.Open);
        (await ReadAsync(second)).Fines.ShouldHaveSingleItem().State.ShouldBe(FineState.Taken);

        var quote = await customer.AskAsync();
        (quote.Choices[0].CreditPaisa, quote.Choices[0].ToPayPaisa).ShouldBe((2 * Fine, quote.Choices[0].TotalPaisa - (2 * Fine)));
        var next = await customer.DoAsync<CustomerTrip>(TripPath, Customers.Book(quote));
        var done = await FinishAsync(app, customer, rider, next.Id);
        (done.EarnPaisa, done.ToPayPaisa).ShouldBe((next.TotalPaisa - done.FeePaisa, next.ToPayPaisa));
        app.Heard.Of<OrderFinished>().ShouldHaveSingleItem().Parts.FineCredit.ShouldBe(2 * Fine);
        (await ReadAsync(customer)).Credits.ShouldAllBe(credit => credit.State == CreditState.Used);
    }

    [Fact]
    public async Task The_same_two_people_again_go_to_the_team_and_the_money_waits()
    {
        await using var app = Open();
        var (customer, rider, trip, _) = await BeginAsync(app);
        await CancelAsync(app, rider, trip.Id);
        await customer.DoAsync<CustomerTrip>($"{TripPath}/stop-search", new StopSearch(trip.Id));
        await rider.DoAsync<OwnWork>("/work/online", new GoOnline());
        var next = await customer.BookAsync();
        await AcceptAsync(app, rider);
        await CancelAsync(app, rider, next.Id);
        using var team = app.SignIn(Permissions.DecideFines);

        var look = (await team.SeeAsync<List<TeamCancel>>(Cancels)).ShouldHaveSingleItem();

        (look.IsSamePair, look.TripId).ShouldBe((true, next.Id));
        (await ReadAsync(customer)).Credits.Select(credit => credit.State).ShouldBe([CreditState.OnTrip, CreditState.Waiting]);
    }

    [Fact]
    public async Task A_questioned_fine_waits_and_a_right_one_comes_back()
    {
        await using var app = Open();
        var (customer, _, trip, _) = await BeginAsync(app);
        var fine = await CancelAsync(app, customer, trip.Id);
        using var stranger = app.SignInCustomer(out _);
        using var team = app.SignIn(Permissions.DecideFines);
        (await stranger.TryAsync($"{Own}/question", new QuestionFine(fine, "Mine?"))).ShouldBe([FineErrorCodes.Unknown]);
        (await customer.TryAsync($"{Own}/question", new QuestionFine(fine, " "))).ShouldNotBeEmpty();

        await customer.DoAsync<OwnFine>($"{Own}/question", new QuestionFine(fine, "The rider asked me to cancel"));
        await customer.DoAsync<OwnFine>($"{Own}/question", new QuestionFine(fine, "Again"));

        (await customer.AskAsync()).Fines.ShouldBeEmpty();
        app.Clock.Move(TimeSpan.FromHours(49));
        var asked = (await team.SeeAsync<List<TeamFine>>(Team)).ShouldHaveSingleItem();
        (asked.Words, asked.IsLate, asked.Reason, asked.CancelledBy).ShouldBe(
            ("The rider asked me to cancel", true, CancelReason.ChangedMind, TripPerson.Customer));
        await team.DoAsync<TeamFine>($"{Team}/answer", new AnswerFine(fine, true, "The rider was near you", asked.Version));
        (await team.SeeAsync<List<TeamFine>>(Team)).ShouldBeEmpty();
        var own = (await ReadAsync(customer)).Fines.ShouldHaveSingleItem();
        (own.State, own.Question!.WasRight, own.Question.Answer).ShouldBe((FineState.Open, true, "The rider was near you"));
        (await customer.AskAsync()).Fines.Count.ShouldBe(1);
        (await customer.TryAsync($"{Own}/question", new QuestionFine(fine, "Once more"))).ShouldBe([FineErrorCodes.Answered]);
        (await team.TryAsync($"{Team}/answer", new AnswerFine(fine, true, "Again", asked.Version))).ShouldNotBeEmpty();
    }

    [Fact]
    public async Task A_fine_can_be_questioned_only_for_some_days()
    {
        await using var app = Open();
        var (customer, _, trip, _) = await BeginAsync(app);
        var fine = await CancelAsync(app, customer, trip.Id);
        app.Clock.Move(TimeSpan.FromDays(31));

        (await customer.TryAsync($"{Own}/question", new QuestionFine(fine, "Late"))).ShouldBe([FineErrorCodes.TooLate]);
    }

    [Fact]
    public async Task A_removed_fine_is_gone_from_the_next_ride()
    {
        await using var app = Open();
        var (customer, _, trip, _) = await BeginAsync(app);
        var fine = await CancelAsync(app, customer, trip.Id);

        await RemoveAsync(app, fine);
        await RemoveAsync(app, fine);

        (await customer.AskAsync()).Fines.ShouldBeEmpty();
        (await ReadAsync(customer)).Credits.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_fine_removed_during_the_ride_is_not_collected()
    {
        await using var app = Open();
        var (customer, rider, trip, _) = await BeginAsync(app);
        var fine = await CancelAsync(app, customer, trip.Id);
        var next = await customer.BookAsync();

        await RemoveAsync(app, fine);

        (await SeeAsync(customer, next.Id)).ToPayPaisa.ShouldBe(next.TotalPaisa);
        (await FinishAsync(app, customer, rider, next.Id)).ToPayPaisa.ShouldBe(next.TotalPaisa);
        app.Heard!.Of<OrderFinished>().ShouldHaveSingleItem().Fines.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_fine_removed_after_it_was_paid_comes_back_on_the_next_ride()
    {
        await using var app = Open();
        var (customer, rider, trip, _) = await BeginAsync(app);
        var fine = await CancelAsync(app, customer, trip.Id);
        await FinishAsync(app, customer, rider, (await customer.BookAsync()).Id);

        await RemoveAsync(app, fine);

        var credit = (await ReadAsync(customer)).Credits.ShouldHaveSingleItem();
        (credit.Reason, credit.Paisa, credit.State).ShouldBe((CreditReason.WrongFine, Fine, CreditState.Open));
        (await customer.AskAsync()).Choices[0].CreditPaisa.ShouldBe(Fine);
    }

    [Fact]
    public async Task A_riders_wrong_fine_is_taken_back_and_the_customer_keeps_the_money()
    {
        await using var app = Open();
        var (customer, rider, trip, account) = await BeginAsync(app);
        var fine = await CancelAsync(app, rider, trip.Id);

        await RemoveAsync(app, fine);

        app.Heard!.Of<EarnerFineRemoved>().ShouldHaveSingleItem().ShouldBe(new EarnerFineRemoved(fine, account));
        (await ReadAsync(customer)).Credits.ShouldHaveSingleItem().State.ShouldBe(CreditState.Open);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_team_decides_about_a_claim_and_never_fines_the_one_who_was_told_it_is_free(bool isOther)
    {
        await using var app = Open();
        var (customer, rider, trip, account) = await BeginAsync(app);
        app.Clock.Move(TimeSpan.FromMinutes(4));
        await SendAsync(customer, trip.Id, await AskAsync(customer, trip.Id, CancelReason.AskedToCancel));
        using var team = app.SignIn(Permissions.DecideFines);
        var look = (await team.SeeAsync<List<TeamCancel>>(Cancels)).ShouldHaveSingleItem();

        var decided = await team.DoAsync<TeamCancel>($"{Cancels}/decide", new DecideCancel(look.Id, isOther, "Asked both", look.Version));

        decided.Decision!.IsOtherAtFault.ShouldBe(isOther);
        app.Heard!.Of<EarnerFined>().Select(fined => fined.EarnerId).ShouldBe(isOther ? [account] : []);
        (await ReadAsync(rider)).Fines.Count.ShouldBe(isOther ? 1 : 0);
        (await ReadAsync(customer)).Fines.ShouldBeEmpty();
        (await team.TryAsync($"{Cancels}/decide", new DecideCancel(look.Id, true, "Again", decided.Version))).ShouldBe([FineErrorCodes.Decided]);
        (await team.TryAsync($"{Cancels}/decide", new DecideCancel(Guid.CreateVersion7(), true, "None", 1))).ShouldBe([FineErrorCodes.Unknown]);
    }

    [Fact]
    public async Task After_many_cancels_comes_a_warning_and_then_a_pause_that_ends_by_itself()
    {
        await using var app = Open();
        await Town.SetAsync(app, RideSettings.PauseAfter, "3");
        var customer = await StartAsync(app);
        var (rider, _) = await AddRiderAsync(app, Near);
        CancelEffect[] effects = new CancelEffect[3];

        for (var turn = 0; turn < effects.Length; turn++)
        {
            var trip = await customer.BookAsync();
            await AcceptAsync(app, rider);
            var shown = await AskAsync(customer, trip.Id, CancelReason.ChangedMind);
            effects[turn] = shown.LeadsTo;
            await SendAsync(customer, trip.Id, shown);
        }

        effects.ShouldBe([CancelEffect.Nothing, CancelEffect.Warning, CancelEffect.Pause]);
        (await ReadAsync(customer)).PausedUntil.ShouldNotBeNull();
        var quote = await customer.AskAsync();
        (await customer.TryAsync(TripPath, Customers.Book(quote))).ShouldBe([FineErrorCodes.Paused]);
        app.Clock.Move(TimeSpan.FromHours(24));
        (await ReadAsync(customer)).PausedUntil.ShouldBeNull();
        (await customer.TryAsync(TripPath, Customers.Book(await customer.AskAsync()))).ShouldBeEmpty();
    }

    [Fact]
    public async Task A_paused_rider_goes_offline_until_the_team_ends_the_pause()
    {
        await using var app = Open();
        await Town.SetAsync(app, RideSettings.PauseAfter, "1");
        var (_, rider, trip, account) = await BeginAsync(app);
        await CancelAsync(app, rider, trip.Id);
        using var team = app.SignIn(Permissions.DecideFines);

        (await rider.TryAsync("/work/online", new GoOnline())).ShouldBe([FineErrorCodes.Paused]);
        (await team.SeeAsync<List<TeamPause>>(Pauses)).ShouldHaveSingleItem().AccountId.ShouldBe(account);
        (await team.TryAsync($"{Pauses}/lift", new LiftPause(account, "Asked for a review"))).ShouldBeEmpty();
        (await team.TryAsync($"{Pauses}/lift", new LiftPause(account, "Again"))).ShouldBe([FineErrorCodes.Unknown]);

        (await rider.TryAsync("/work/online", new GoOnline())).ShouldBeEmpty();
    }

    [Fact]
    public async Task Cancels_for_safety_or_because_of_the_other_person_do_not_count()
    {
        await using var app = Open();
        await Town.SetAsync(app, RideSettings.PauseAfter, "1");
        var (customer, _, trip, _) = await BeginAsync(app);

        var shown = await AskAsync(customer, trip.Id, CancelReason.Unsafe);
        await SendAsync(customer, trip.Id, shown);

        shown.LeadsTo.ShouldBe(CancelEffect.Nothing);
        (await ReadAsync(customer)).PausedUntil.ShouldBeNull();
    }

    [Fact]
    public async Task Only_the_team_sees_the_lists()
    {
        await using var app = Open();
        using var person = app.SignIn();

        foreach (var page in new[] { Team, Cancels, Pauses })
        {
            (await person.TrySeeAsync(page)).ShouldNotBeEmpty();
        }
    }

    [Fact]
    public async Task A_closed_account_leaves_no_fine_and_gets_no_share()
    {
        await using var app = Open();
        var (customer, rider, trip, account) = await BeginAsync(app);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip.Id, null));
        var fine = await CancelAsync(app, customer, trip.Id);

        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(account, app.Clock.GetUtcNow()));

        var known = await app.UseAsync(services => services.GetRequiredService<IFineStore>().FindAsync(fine, Token));
        known!.Gift.ShouldBeNull();
        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(known.AccountId, app.Clock.GetUtcNow()));
        (await app.UseAsync(services => services.GetRequiredService<IFineStore>().FindAsync(fine, Token))).ShouldBeNull();
    }

    [Theory]
    [InlineData(1000, 0)]
    [InlineData(2000, 2000)]
    [InlineData(3500, 3500)]
    public void Money_off_never_passes_the_price(long price, long credit)
    {
        var extras = new TripExtras([], [new CarriedPart(Guid.CreateVersion7(), 2000), new CarriedPart(Guid.CreateVersion7(), 1500)]);

        extras.Fit(price).CreditPaisa().ShouldBe(credit);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private RidesApp Open() => new(containers) { Heard = new HeardEvents() };

    private static async Task<(HttpClient Customer, HttpClient Rider, CustomerTrip Trip, Guid RiderAccount)> BeginAsync(RidesApp app)
    {
        var customer = await StartAsync(app);
        var (rider, account) = await AddRiderAsync(app, Near);
        var trip = await customer.BookAsync();
        await AcceptAsync(app, rider);
        return (customer, rider, trip, account);
    }

    private static async Task<RiderTrip> FinishAsync(RidesApp app, HttpClient customer, HttpClient rider, Guid trip)
    {
        await AcceptAsync(app, rider);
        await rider.DoAsync<RiderTrip>($"{WorkPath}/arrive", new ArriveAtPickup(trip, null));
        await DriveOffAsync(customer, rider, trip);
        return await rider.DoAsync<RiderTrip>($"{WorkPath}/finish", new FinishTrip(trip, Town.Goal, null));
    }

    private static async Task<Guid> CancelAsync(RidesApp app, HttpClient person, Guid trip)
    {
        app.Clock.Move(TimeSpan.FromMinutes(4));
        var shown = await AskAsync(person, trip, CancelReason.ChangedMind);
        shown.FinePaisa.ShouldBe(Fine);
        await SendAsync(person, trip, shown);
        return shown.Number;
    }

    private static Task<ShownCancel> AskAsync(HttpClient person, Guid trip, CancelReason reason) =>
        person.DoAsync<ShownCancel>($"{TripPath}/cancel/ask", new AskCancel(trip, reason));

    private static async Task SendAsync(HttpClient person, Guid trip, ShownCancel shown) =>
        (await person.TryAsync($"{TripPath}/cancel", new CancelTrip(trip, shown.Number))).ShouldBeEmpty();

    private static Task<OwnFines> ReadAsync(HttpClient person) => person.SeeAsync<OwnFines>(Own);

    private static async Task RemoveAsync(RidesApp app, Guid fine)
    {
        using var team = app.SignIn(Permissions.DecideFines);
        var version = await app.UseAsync(async services => (await services.GetRequiredService<IFineStore>().FindAsync(fine, Token))!.Version);
        (await team.TryAsync($"{Team}/answer", new AnswerFine(fine, false, "It was a mistake", version))).ShouldBeEmpty();
    }
}
