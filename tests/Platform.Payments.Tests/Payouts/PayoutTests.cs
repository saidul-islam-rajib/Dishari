using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Earnings;
using Platform.Payments.Domain.Payouts;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Payouts;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Tests.Running;
using Platform.Testing;

namespace Platform.Payments.Tests.Payouts;

public sealed class PayoutTests(Containers containers)
{
    private const string Money = "/payouts";
    private const string Ask = "/payouts/ask";
    private const string Places = "/payout-places";
    private const string Team = "/admin/payouts";
    private const string Good = "01712345678";
    private const string RefusedNumber = "01712340000";
    private const string Silent = "01712349999";
    private const string Lost = "01712348888";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Every_day_a_rider_gets_what_was_earned_less_the_fees()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 20_000);
        await OweAsync(app, 2_000);

        await RunDayAsync(app);
        await RunDayAsync(app);
        await app.SendMoneyAsync();

        var money = await rider.SeeAsync<OwnMoney>(Money);
        money.Ways.Select(way => way.Key).ShouldBe(["bkash", "nagad", "bank"]);
        money.Ways[^1].Fields.ShouldBe(["bank", "branch"]);
        var payout = money.Payouts.Items.ShouldHaveSingleItem();
        (payout.Paisa, payout.State, payout.Way, payout.LastDigits).ShouldBe((18_000, PayoutState.Sent, "bkash", "5678"));
        (money.OwedPaisa, money.FeesPaisa, money.ReadyPaisa).ShouldBe((0, 0, 0));
        app.Heard!.Of<PayoutFinished>().ShouldHaveSingleItem().IsSent.ShouldBeTrue();
        (await app.SumAsync(Purpose.Payouts)).ShouldBe(0);
        (await app.SumAsync(Purpose.OnTheWay)).ShouldBe(-18_000 - 100);
    }

    [Fact]
    public async Task Before_the_hour_nothing_goes_out()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 20_000);

        await RunDayAsync(app, hour: 9, minute: 59);
        (await rider.SeeAsync<OwnMoney>(Money)).Payouts.Items.ShouldBeEmpty();
        await RunDayAsync(app, hour: 10, day: 0);

        (await rider.SeeAsync<OwnMoney>(Money)).Payouts.Items.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Two_runs_and_a_request_at_once_pay_once()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 20_000);
        MoveTo(app, 1, 11, 0);
        var watch = app.Services.GetServices<IHostedService>().OfType<PayoutWatch>().Single();

        await Task.WhenAll(
            [.. Enumerable.Range(0, 3).Select(_ => watch.RunOnceAsync(Token)), .. Enumerable.Range(0, 3).Select(_ => rider.TryAsync(Ask, new { }))]);
        await app.SendMoneyAsync();

        (await rider.SeeAsync<OwnMoney>(Money)).Payouts.Items.ShouldHaveSingleItem().Paisa.ShouldBe(20_000);
        (await app.StandOfAsync(app.Payer)).ShouldBe((0, 0));
    }

    [Fact]
    public async Task A_rider_may_ask_for_the_money_at_any_time()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 4_999);
        (await rider.TryAsync(Ask, new { })).ShouldBe([PayoutErrorCodes.TooLittle]);
        await EarnAsync(app, 1);

        var money = await rider.DoAsync<OwnMoney>(Ask, new { });

        money.Payouts.Items.ShouldHaveSingleItem().State.ShouldBe(PayoutState.Sending);
        await EarnAsync(app, 9_000);
        (await rider.TryAsync(Ask, new { })).ShouldBe([PayoutErrorCodes.OneOnItsWay]);
        await app.SendMoneyAsync();
        (await rider.DoAsync<OwnMoney>(Ask, new { })).Payouts.Items.Select(payout => payout.Paisa).ShouldBe([9_000, 5_000]);
    }

    [Fact]
    public async Task A_refused_payout_gives_everything_back_and_asks_for_another_number()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, RefusedNumber);
        await EarnAsync(app, 20_000);
        await rider.DoAsync<OwnMoney>(Ask, new { });
        (await OrdersAsync(app)).ShouldAllBe(order => order.PayoutId != null);

        await app.SendMoneyAsync();

        var money = await rider.SeeAsync<OwnMoney>(Money);
        (money.OwedPaisa, money.Places.InUse, money.Places.LastEnding).ShouldBe((20_000, null, PlaceEnd.Refused));
        money.Payouts.Items[0].State.ShouldBe(PayoutState.Refused);
        app.Heard!.Of<PayoutFinished>().ShouldHaveSingleItem().IsSent.ShouldBeFalse();
        (await OrdersAsync(app)).ShouldAllBe(order => order.PayoutId == null);
        (await rider.TryAsync(Ask, new { })).ShouldBe([PayoutErrorCodes.NoPlace]);

        await AddPlaceAsync(app, rider, Good);
        await rider.DoAsync<OwnMoney>(Ask, new { });
        await app.SendMoneyAsync();
        (await app.StandOfAsync(app.Payer)).ShouldBe((0, 0));
    }

    [Theory]
    [InlineData(Silent)]
    [InlineData(Lost)]
    public async Task Without_an_answer_the_same_payout_is_asked_again_and_no_second_one_starts(string number)
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, number);
        await EarnAsync(app, 20_000);
        await rider.DoAsync<OwnMoney>(Ask, new { });

        for (var round = 0; round < 4; round++)
        {
            await app.SendMoneyAsync();
            app.Clock.Move(TimeSpan.FromHours(2));
        }

        await EarnAsync(app, 7_000);
        await RunDayAsync(app);

        (await rider.SeeAsync<OwnMoney>(Money)).Payouts.Items.ShouldHaveSingleItem().State.ShouldBe(PayoutState.Sending);
        (await app.StandOfAsync(app.Payer)).OwedTo.ShouldBe(7_000);
    }

    [Fact]
    public async Task A_large_payout_waits_for_a_second_person()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 500_000);
        await RunDayAsync(app);
        await app.SendMoneyAsync();
        using var team = app.SignIn(Permissions.ViewMoney, Permissions.ApproveMoney);
        var row = (await team.SeeAsync<Page<PayoutRow>>($"{Team}?state=Approval")).Items.ShouldHaveSingleItem();
        (row.AccountId, row.Paisa).ShouldBe((app.Payer, 500_000));

        app.SignedIn.Change(app.Payer, Permissions.ApproveMoney);
        (await rider.TryAsync($"{Team}/approve", new ApprovePayout(row.Id))).ShouldBe([PayoutErrorCodes.OwnPayout]);
        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => team.TryAsync($"{Team}/approve", new ApprovePayout(row.Id))));
        answers.Count(answer => answer.Length == 0).ShouldBe(1);
        (await team.TryAsync($"{Team}/stop", new StopPayout(row.Id, "too late"))).ShouldBe([PayoutErrorCodes.AlreadyDecided]);
        await app.SendMoneyAsync();

        (await rider.SeeAsync<OwnMoney>(Money)).Payouts.Items.ShouldHaveSingleItem().State.ShouldBe(PayoutState.Sent);
    }

    [Fact]
    public async Task Just_below_the_limit_nobody_has_to_approve()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 499_999);

        (await rider.DoAsync<OwnMoney>(Ask, new { })).Payouts.Items[0].State.ShouldBe(PayoutState.Sending);
    }

    [Fact]
    public async Task A_stopped_payout_gives_the_money_back()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 500_000);
        await rider.DoAsync<OwnMoney>(Ask, new { });
        using var team = app.SignIn(Permissions.ViewMoney, Permissions.ApproveMoney);
        var row = (await team.SeeAsync<Page<PayoutRow>>(Team)).Items[0];

        (await team.TryAsync($"{Team}/stop", new StopPayout(row.Id, null))).ShouldBe([RequestErrorCodes.Required]);
        (await team.DoAsync<PayoutRow>($"{Team}/stop", new StopPayout(row.Id, "The number belongs to somebody else"))).State
            .ShouldBe(PayoutState.Stopped);
        await app.SendMoneyAsync();

        (await app.StandOfAsync(app.Payer)).OwedTo.ShouldBe(500_000);
        (await rider.TryAsync(Ask, new { })).ShouldBe([PayoutErrorCodes.NoPlace]);
        (await team.TryAsync($"{Team}/approve", new ApprovePayout(Guid.NewGuid()))).ShouldBe([PayoutErrorCodes.Unknown]);
    }

    [Fact]
    public async Task A_new_number_waits_a_day_and_the_old_one_is_used_until_then()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 20_000);
        var places = await rider.DoAsync<OwnPlaces>(Places, Place("01898765432"));
        (places.InUse!.LastDigits, places.Waiting!.LastDigits).ShouldBe(("5678", "5432"));
        app.Heard!.Of<PayoutPlaceAdded>()[^1].LastDigits.ShouldBe("5432");

        app.Clock.Move(TimeSpan.FromHours(23));
        (await rider.DoAsync<OwnMoney>(Ask, new { })).Payouts.Items[0].LastDigits.ShouldBe("5678");
        await app.SendMoneyAsync();
        app.Clock.Move(TimeSpan.FromHours(1));
        await EarnAsync(app, 20_000);

        (await rider.DoAsync<OwnMoney>(Ask, new { })).Payouts.Items[0].LastDigits.ShouldBe("5432");
        (await LivingPlacesAsync(app)).ShouldBe(1);
    }

    [Fact]
    public async Task The_first_number_waits_too_and_can_be_taken_away()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);
        await EarnAsync(app, 20_000);
        (await rider.TryAsync(Ask, new { })).ShouldBe([PayoutErrorCodes.NoPlace]);
        var added = await rider.DoAsync<OwnPlaces>(Places, Place(Good));
        (await rider.TryAsync(Ask, new { })).ShouldBe([PayoutErrorCodes.PlaceWaits]);

        using var other = app.SignIn();
        (await other.TryAsync($"{Places}/remove", new RemovePayoutPlace(added.Waiting!.Id))).ShouldBe([PayoutErrorCodes.UnknownPlace]);
        (await rider.DoAsync<OwnPlaces>($"{Places}/remove", new RemovePayoutPlace(added.Waiting.Id)))
            .ShouldBe(new OwnPlaces(null, null, PlaceEnd.Removed));
        (await rider.TryAsync($"{Places}/remove", new RemovePayoutPlace(added.Waiting.Id))).ShouldBe([PayoutErrorCodes.UnknownPlace]);
    }

    [Fact]
    public async Task Two_numbers_added_at_once_leave_one_waiting()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(number => rider.DoAsync<OwnPlaces>(Places, Place($"0171234567{number}"))));
        await rider.DoAsync<OwnPlaces>(Places, Place("01712345670"));
        await rider.DoAsync<OwnPlaces>(Places, Place("01712345670"));

        (await LivingPlacesAsync(app)).ShouldBe(1);
        (await rider.SeeAsync<OwnMoney>(Money)).Places.Waiting!.LastDigits.ShouldBe("5670");
    }

    [Theory]
    [InlineData("card", Good, "Rahim", PayoutErrorCodes.UnknownWay)]
    [InlineData(null, Good, "Rahim", PayoutErrorCodes.UnknownWay)]
    [InlineData("bkash", "12345", "Rahim", RequestErrorCodes.WrongFormat)]
    [InlineData("bkash", null, "Rahim", RequestErrorCodes.WrongFormat)]
    [InlineData("bkash", Good, " ", RequestErrorCodes.Required)]
    [InlineData("bank", "1234567890", "Rahim", RequestErrorCodes.Required)]
    public async Task A_wrong_place_is_refused(string? way, string? number, string holder, string code)
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);

        (await rider.TryAsync(Places, new AddPayoutPlace(way, number, holder, null))).ShouldBe([code]);
    }

    [Fact]
    public async Task A_bank_account_needs_its_bank_and_branch()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);
        var fields = new Dictionary<string, string> { ["bank"] = "Sonali Bank", ["branch"] = "Mirpur" };

        (await rider.DoAsync<OwnPlaces>(Places, new AddPayoutPlace("bank", "1234567890", "Rahim", fields))).Waiting!.Way.ShouldBe("bank");
    }

    [Fact]
    public async Task Nothing_goes_out_without_a_company_account_and_nothing_is_lost()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 20_000);

        await RunDayAsync(app);

        (await rider.TryAsync(Ask, new { })).ShouldBe([PayoutErrorCodes.Closed]);
        (await rider.SeeAsync<OwnMoney>(Money)).ReadyPaisa.ShouldBe(20_000);
    }

    [Fact]
    public async Task A_fine_is_shown_before_and_taken_with_the_payout()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await EarnAsync(app, 20_000);
        await app.HearAsync<EarnerFinedConsumer, EarnerFined>(
            new EarnerFined(Guid.NewGuid(), app.Payer, 2_000, app.Clock.GetUtcNow()));
        var money = await rider.SeeAsync<OwnMoney>(Money);
        (money.OwedPaisa, money.FinesPaisa, money.ReadyPaisa).ShouldBe((20_000, 2_000, 18_000));

        (await rider.DoAsync<OwnMoney>(Ask, new { })).Payouts.Items[0].Paisa.ShouldBe(18_000);

        app.Heard!.Of<EarnerFineTaken>().Count.ShouldBe(1);
    }

    [Fact]
    public async Task A_payout_opens_cash_trips_again()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);
        await OweAsync(app, 50_000);
        await EarnAsync(app, 30_000);
        (await app.StandOfAsync(app.Payer)).ShouldBe((30_000, 50_000));
        await EarnAsync(app, 30_000);
        await RunDayAsync(app);

        (await app.StandOfAsync(app.Payer)).ShouldBe((0, 0));
        app.Heard!.Of<FeeDebtChanged>().Select(change => change.IsOver).ShouldBe([true, false]);
    }

    [Fact]
    public async Task Payouts_come_in_pages_and_only_the_team_sees_all()
    {
        await using var app = await StartAsync();
        using var rider = await RiderAsync(app, Good);

        for (var day = 0; day < 3; day++)
        {
            await EarnAsync(app, 10_000);
            await rider.DoAsync<OwnMoney>(Ask, new { });
            await app.SendMoneyAsync();
            app.Clock.Move(TimeSpan.FromMinutes(1));
        }

        var first = (await rider.SeeAsync<OwnMoney>($"{Money}?size=2")).Payouts;
        (first.Items.Count, first.HasMore).ShouldBe((2, true));
        (await rider.SeeAsync<OwnMoney>($"{Money}?size=2&after={first.Items[1].Id}")).Payouts.Items.Count.ShouldBe(1);
        using var other = app.SignIn();
        (await other.SeeAsync<OwnMoney>(Money)).Payouts.Items.ShouldBeEmpty();
        (await other.GetAsync(Team, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        using var viewer = app.SignIn(Permissions.ViewMoney);
        (await viewer.SeeAsync<Page<PayoutRow>>($"{Team}?accountId={app.Payer}")).Items.Count.ShouldBe(3);
        (await viewer.TryAsync($"{Team}/approve", new ApprovePayout(Guid.NewGuid()))).ShouldBe([RequestErrorCodes.NotAllowed]);
    }

    private static AddPayoutPlace Place(string number) => new("bkash", number, "Rahim Uddin", null);

    private static HttpClient Rider(PaymentsApp app)
    {
        var rider = app.CreateClient();
        app.Payer = app.SignedIn.Add(rider);
        return rider;
    }

    private static async Task<HttpClient> RiderAsync(PaymentsApp app, string number)
    {
        var rider = Rider(app);
        await AddPlaceAsync(app, rider, number);
        return rider;
    }

    private static async Task AddPlaceAsync(PaymentsApp app, HttpClient rider, string number)
    {
        await rider.DoAsync<OwnPlaces>(Places, Place(number));
        app.Clock.Move(TimeSpan.FromHours(24));
    }

    private static Task EarnAsync(PaymentsApp app, long paisa) => app.FinishAsync(
        app.Trip(new OrderParts(paisa, paisa, 0, 0, 0), isCash: false) with { EarnerId = app.Payer });

    private static Task OweAsync(PaymentsApp app, long paisa) => app.FinishAsync(
        app.Trip(new OrderParts(paisa, 0, paisa, 0, 0)) with { EarnerId = app.Payer });

    private static void MoveTo(PaymentsApp app, int day, int hour, int minute)
    {
        var calendar = app.Services.GetRequiredService<LocalCalendar>();
        var target = calendar.StartOf(calendar.DayOf(app.Clock.GetUtcNow()).AddDays(day)).AddHours(hour).AddMinutes(minute);

        if (target > app.Clock.GetUtcNow())
        {
            app.Clock.Move(target - app.Clock.GetUtcNow());
        }
    }

    private static async Task RunDayAsync(PaymentsApp app, int hour = 10, int minute = 0, int day = 1)
    {
        MoveTo(app, day, hour, minute);
        await app.Services.GetServices<IHostedService>().OfType<PayoutWatch>().Single().RunOnceAsync(Token);
    }

    private static Task<FinishedOrder[]> OrdersAsync(PaymentsApp app) => app.UseAsync(services =>
        services.GetRequiredService<PaymentsContext>().Set<FinishedOrder>().AsNoTracking().ToArrayAsync(Token));

    private static Task<int> LivingPlacesAsync(PaymentsApp app) => app.UseAsync(services =>
        services.GetRequiredService<PaymentsContext>().Set<PayoutPlace>().CountAsync(place => place.EndedAt == null, Token));

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        return app;
    }
}
