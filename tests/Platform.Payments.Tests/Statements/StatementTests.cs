using Platform.Testing;
using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Application;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Application.Refunds;
using Platform.Payments.Application.Statements;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Payouts;
using Platform.Payments.Tests.Running;

namespace Platform.Payments.Tests.Statements;

public sealed class StatementTests(Containers containers)
{
    private readonly Guid _rider = Guid.NewGuid();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_week_of_earnings_equals_what_was_paid_out()
    {
        await using var app = await StartAsync();
        using var rider = SignIn(app, _rider);
        await rider.DoAsync<OwnPlaces>("/payout-places", new AddPayoutPlace("bkash", "01712345678", "Rahim Uddin", null));
        var first = Today(app);
        var fine = new CollectedFine(Guid.NewGuid(), 2_000, Guid.NewGuid(), 1_500);
        await FinishPaidAsync(app, app.Trip(new OrderParts(20_000, 5_000, 3_000, 1_000, 0), isCash: false), 16_000);
        await FinishAsync(app, app.Trip(new OrderParts(10_000, 0, 1_500, 0, 0), isCash: true, fine));
        await app.HearAsync<OrderFinishedConsumer, OrderFinished>(
            app.Trip(new OrderParts(5_000, 0, 500, 0, 0), isCash: true, new CollectedFine(Guid.NewGuid(), 2_000, _rider, 1_000)));
        await app.HearAsync<RewardGivenConsumer, RewardGiven>(
            new RewardGiven(Guid.NewGuid(), _rider, 10_000, app.Clock.GetUtcNow()));
        await app.HearAsync<EarnerFinedConsumer, EarnerFined>(
            new EarnerFined(Guid.NewGuid(), _rider, 2_000, app.Clock.GetUtcNow()));
        MoveTo(app, 2, 10);
        await FinishPaidAsync(app, app.Trip(new OrderParts(30_000, 0, 4_500, 0, 0), isCash: false), 30_000);
        await app.Services.GetServices<IHostedService>().OfType<PayoutWatch>().Single().RunOnceAsync(Token);
        await app.SendMoneyAsync();

        var statement = await rider.SeeAsync<Statement>($"/statement?from={first:O}&to={Today(app):O}");

        (statement.Orders.Count, statement.Orders.EarnedPaisa, statement.Orders.CashPaisa).ShouldBe((3, 52_000, 10_000));
        Part(statement, StatementPart.Orders).ShouldBe(42_000);
        Part(statement, StatementPart.Rewards).ShouldBe(10_000);
        Part(statement, StatementPart.FineShares).ShouldBe(1_000);
        Part(statement, StatementPart.FinesCollected).ShouldBe(-2_000);
        Part(statement, StatementPart.OwnFines).ShouldBe(-2_000);
        Part(statement, StatementPart.Payouts).ShouldBe(-49_000);
        (statement.StartPaisa, statement.EndPaisa, statement.Lines.Count).ShouldBe((0, 0, 6));
        (await rider.SeeAsync<OwnMoney>("/payouts")).Payouts.Items.Sum(payout => payout.Paisa).ShouldBe(49_000);
        var earnings = await rider.SeeAsync<EarningsReport>($"/earnings?from={first:O}&to={Today(app):O}");
        (earnings.Totals, earnings.NotReadyPaisa).ShouldBe((statement.Orders, 0));
        earnings.Days.Select(day => (day.Day, day.Totals.Count)).ShouldBe([(Today(app), 1), (first, 2)]);
        var later = await rider.SeeAsync<Statement>($"/statement?from={first.AddDays(1):O}&to={Today(app):O}");
        (later.StartPaisa, later.EndPaisa).ShouldBe((25_500, 0));
        (later.StartPaisa + later.Lines.Sum(line => line.Paisa)).ShouldBe(0);
    }

    [Fact]
    public async Task A_day_begins_and_ends_at_midnight_in_Dhaka()
    {
        await using var app = await StartAsync();
        using var rider = SignIn(app, _rider);
        var midnight = app.Services.GetRequiredService<LocalCalendar>().StartOf(Today(app));
        var parts = new OrderParts(10_000, 0, 0, 0, 0);
        await FinishAsync(app, app.Trip(parts) with { FinishedAt = midnight.AddMilliseconds(-1) });
        await FinishAsync(app, app.Trip(parts) with { FinishedAt = midnight });

        var today = await rider.SeeAsync<EarningsReport>($"/earnings?from={Today(app):O}&to={Today(app):O}");
        today.Totals.Count.ShouldBe(1);
        var both = await rider.SeeAsync<EarningsReport>($"/earnings?from={Today(app).AddDays(-1):O}&to={Today(app):O}");
        both.Days.Select(day => day.Totals.Count).ShouldBe([1, 1]);
        (await rider.SeeAsync<Page<EarnedOrder>>($"/earnings/orders?from={Today(app):O}&to={Today(app):O}")).Items.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Each_trip_says_what_happens_with_its_money()
    {
        await using var app = await StartAsync();
        using var rider = SignIn(app, _rider);
        var parts = new OrderParts(10_000, 0, 1_000, 500, 0);
        await FinishAsync(app, app.Trip(parts));
        var unpaid = app.Trip(parts, isCash: false);
        await FinishAsync(app, unpaid);
        await FinishAsync(app, app.Trip(parts, isCash: false) with { WaitsForCheck = true });
        var refused = app.Trip(parts, isCash: false) with { WaitsForCheck = true };
        await FinishAsync(app, refused);
        await app.HearAsync<OrderRefusedConsumer, OrderRefused>(new OrderRefused(refused.Kind, refused.OrderId));
        var period = $"from={Today(app):O}&to={Today(app):O}";

        var page = await rider.SeeAsync<Page<EarnedOrder>>($"/earnings/orders?{period}&size=3");
        var rest = await rider.SeeAsync<Page<EarnedOrder>>($"/earnings/orders?{period}&size=3&after={page.Items[^1].OrderId}");

        page.HasMore.ShouldBeTrue();
        EarnedOrder[] all = [.. page.Items, .. rest.Items];
        all.Select(order => order.State).ShouldBe(
            [EarnedState.NotReal, EarnedState.BeingChecked, EarnedState.WaitsForMoney, EarnedState.Ready], ignoreOrder: true);
        all.Single(order => order.IsCash).ShouldSatisfyAllConditions(
            order => order.EarnedPaisa.ShouldBe(9_500), order => order.CashPaisa.ShouldBe(10_500));
        var earnings = await rider.SeeAsync<EarningsReport>($"/earnings?{period}");
        (earnings.Totals.Count, earnings.NotReadyPaisa).ShouldBe((3, 19_000));
        await app.PayAsync(unpaid.PayerId, unpaid.OrderId, 10_500);
        (await rider.SeeAsync<EarningsReport>($"/earnings?{period}")).NotReadyPaisa.ShouldBe(9_500);
    }

    [Fact]
    public async Task Nothing_earned_is_an_empty_page_and_a_wrong_period_is_refused()
    {
        await using var app = await StartAsync();
        using var rider = SignIn(app, _rider);

        var statement = await rider.SeeAsync<Statement>("/statement?from=2028-01-01&to=2028-12-31");
        (statement.Orders.Count, statement.Lines.Count, statement.EndPaisa).ShouldBe((0, 0, 0));
        (await rider.SeeAsync<EarningsReport>("/earnings?from=2026-12-01&to=2026-12-01")).Days.ShouldBeEmpty();

        foreach (var period in new[] { "from=2026-01-02&to=2026-01-01", "from=2026-01-01&to=2027-01-02", "from=2026-01-01&to=9999-12-31" })
        {
            (await rider.GetAsync($"/statement?{period}", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await rider.GetAsync($"/earnings?{period}", Token)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using var nobody = app.CreateClient();
        (await nobody.GetAsync("/receipts", Token)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_receipt_shows_every_part_and_what_came_back()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(20_000, 3_000, 1_000, 500, 1_000), isCash: false, new CollectedFine(Guid.NewGuid(), 2_000, null, 0));
        await app.PayAsync(trip.PayerId, trip.OrderId, 18_500);
        await app.FinishAsync(trip);
        using var team = app.SignIn(Permissions.GiveRefunds);
        await team.DoAsync<RefundRow>("/admin/refunds", new AskRefund("trip", trip.OrderId, trip.PayerId, 700, "A long way round"));
        using var payer = SignIn(app, trip.PayerId);

        var receipt = await payer.SeeAsync<Receipt>($"/receipts/trip/{trip.OrderId}");

        receipt.ShouldSatisfyAllConditions(
            one => one.Way.ShouldBe("bkash"),
            one => (one.PricePaisa, one.DiscountPaisa, one.FineCreditPaisa, one.TipPaisa, one.FinesPaisa)
                .ShouldBe((20_000, 3_000, 1_000, 500, 2_000)),
            one => (one.PaidPaisa, one.BackPaisa).ShouldBe((18_500, 700)));
        using var stranger = SignIn(app, trip.EarnerId);
        (await stranger.GetAsync($"/receipts/trip/{trip.OrderId}", Token)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Receipts_of_trips_and_packages_are_one_list_in_order()
    {
        await using var app = await StartAsync();
        var payer = Guid.NewGuid();
        await app.PayAsync(payer, Guid.NewGuid(), 50_000, "pass");
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await app.FinishAsync(app.Trip(new OrderParts(10_000, 0, 0, 0, 0)) with { PayerId = payer });
        app.Clock.Move(TimeSpan.FromMinutes(1));
        var paid = app.Trip(new OrderParts(12_000, 0, 0, 0, 0), isCash: false) with { PayerId = payer };
        await app.PayAsync(payer, paid.OrderId, 12_000);
        await app.FinishAsync(paid with { FinishedAt = app.Clock.GetUtcNow() });
        using var client = SignIn(app, payer);

        var page = await client.SeeAsync<Page<Receipt>>("/receipts?size=2");
        page.Items.Select(receipt => receipt.PaidPaisa).ShouldBe([12_000, 10_000]);
        page.HasMore.ShouldBeTrue();
        var before = Uri.EscapeDataString(page.Items[^1].At.ToString("O"));
        var last = (await client.SeeAsync<Page<Receipt>>($"/receipts?size=2&before={before}")).Items.ShouldHaveSingleItem();
        (last.Kind, last.PaidPaisa, last.PricePaisa).ShouldBe(("pass", 50_000, null));
    }

    [Fact]
    public async Task The_team_finds_every_payment_with_what_went_back()
    {
        await using var app = await StartAsync();
        var (cash, digital) = (app.Trip(new OrderParts(10_000, 0, 0, 500, 0)), app.Trip(new OrderParts(20_000, 0, 0, 0, 0), isCash: false));
        await app.FinishAsync(cash);
        app.Clock.Move(TimeSpan.FromMinutes(1));
        await app.PayAsync(digital.PayerId, digital.OrderId, 20_000);
        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(
            new ChargeWanted("trip", Guid.NewGuid(), Guid.NewGuid(), 7_000, app.Clock.GetUtcNow().AddMinutes(30)));
        using var team = app.SignIn(Permissions.ViewMoney, Permissions.GiveRefunds);
        await team.DoAsync<RefundRow>("/admin/refunds", new AskRefund("trip", digital.OrderId, digital.PayerId, 700, "A long way round"));
        await team.DoAsync<RefundRow>("/admin/refunds", new AskRefund("trip", cash.OrderId, cash.PayerId, 300, "A long way round"));

        var all = await team.SeeAsync<Page<PaymentRow>>("/admin/payments");
        all.Items.Select(row => (row.Paisa, row.BackPaisa, row.IsCash)).ShouldBe([(7_000, 0, false), (20_000, 700, false), (10_500, 300, true)]);
        (await team.SeeAsync<Page<PaymentRow>>("/admin/payments?state=Paid")).Items.Count.ShouldBe(2);
        (await team.SeeAsync<Page<PaymentRow>>("/admin/payments?state=Open")).Items.ShouldHaveSingleItem().Paisa.ShouldBe(7_000);
        (await team.SeeAsync<Page<PaymentRow>>($"/admin/payments?personId={cash.PayerId}")).Items.ShouldHaveSingleItem().OrderId.ShouldBe(cash.OrderId);
        (await team.SeeAsync<Page<PaymentRow>>($"/admin/payments?orderId={digital.OrderId}")).Items.ShouldHaveSingleItem();
        var first = await team.SeeAsync<Page<PaymentRow>>("/admin/payments?size=1");
        first.HasMore.ShouldBeTrue();
        var before = Uri.EscapeDataString(first.Items[0].At.ToString("O"));
        (await team.SeeAsync<Page<PaymentRow>>($"/admin/payments?before={before}")).Items.Count.ShouldBe(2);
        using var customer = app.SignIn();
        (await customer.GetAsync("/admin/payments", Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static long Part(Statement statement, StatementPart part) =>
        statement.Lines.Single(line => line.Part == part).Paisa;

    private static DateOnly Today(PaymentsApp app) =>
        app.Services.GetRequiredService<LocalCalendar>().DayOf(app.Clock.GetUtcNow());

    private static void MoveTo(PaymentsApp app, int day, int hour)
    {
        var calendar = app.Services.GetRequiredService<LocalCalendar>();
        app.Clock.Move(calendar.StartOf(Today(app).AddDays(day)).AddHours(hour) - app.Clock.GetUtcNow());
    }

    private static HttpClient SignIn(PaymentsApp app, Guid account)
    {
        var client = app.CreateClient();
        app.SignedIn.Use(client, account);
        return client;
    }

    private Task FinishAsync(PaymentsApp app, OrderFinished finished) => app.FinishAsync(finished with { EarnerId = _rider });

    private async Task FinishPaidAsync(PaymentsApp app, OrderFinished finished, long paisa)
    {
        await app.PayAsync(finished.PayerId, finished.OrderId, paisa);
        await FinishAsync(app, finished);
    }

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        MoveTo(app, 1, 12);
        await app.OpenCompanyAsync();
        return app;
    }
}
