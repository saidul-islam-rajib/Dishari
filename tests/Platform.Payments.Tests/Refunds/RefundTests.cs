using Platform.Testing;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Application;
using Platform.Domain;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Bank;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Refunds;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Domain.Transfers;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Tests.Running;

namespace Platform.Payments.Tests.Refunds;

public sealed class RefundTests(Containers containers)
{
    private const string Path = "/admin/refunds";
    private const string Reason = "The rider took a long way round";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_small_refund_goes_back_the_way_it_was_paid()
    {
        await using var app = await StartAsync();
        var trip = await PaidTripAsync(app, 20_000);
        using var team = Giver(app);

        var row = await team.DoAsync<RefundRow>(Path, Ask(trip, 5_000));
        (row.State, row.Route, row.Cause).ShouldBe((RefundState.Sending, RefundRoute.Company, RefundCause.Decided));
        await app.SendMoneyAsync();

        (await team.SeeAsync<Page<RefundRow>>($"{Path}?orderId={trip.OrderId}")).Items.ShouldHaveSingleItem().State.ShouldBe(RefundState.Sent);
        var finished = app.Heard!.Of<RefundFinished>().ShouldHaveSingleItem();
        (finished.OrderId, finished.Paisa, finished.GoesToPayouts).ShouldBe((trip.OrderId, 5_000, false));
        (await app.StandOfAsync(trip.EarnerId)).OwedTo.ShouldBe(20_000);
        (await app.SumAsync(Purpose.Goodwill)).ShouldBe(5_000);
        (await app.SumAsync(Purpose.Orders)).ShouldBe(0);
    }

    [Fact]
    public async Task Never_more_than_was_paid_goes_back_even_at_once()
    {
        await using var app = await StartAsync();
        var trip = await PaidTripAsync(app, 20_000);
        using var team = Giver(app);
        (await team.TryAsync(Path, Ask(trip, 20_001))).ShouldBe([RefundErrorCodes.TooMuch]);

        var answers = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => team.TryAsync(Path, Ask(trip, 8_000))));

        answers.Count(answer => answer.Length == 0).ShouldBe(2);
        (await team.TryAsync(Path, Ask(trip, 4_000))).ShouldBeEmpty();
        (await team.TryAsync(Path, Ask(trip, 1))).ShouldBe([RefundErrorCodes.NothingPaid]);
    }

    [Fact]
    public async Task A_large_refund_needs_somebody_else()
    {
        await using var app = await StartAsync();
        var trip = await PaidTripAsync(app, 600_000);
        using var first = app.SignIn(Permissions.GiveRefunds, Permissions.ApproveMoney);
        using var second = app.SignIn(Permissions.ApproveMoney);

        var row = await first.DoAsync<RefundRow>(Path, Ask(trip, 500_000));
        row.State.ShouldBe(RefundState.Approval);
        await app.SendMoneyAsync();
        (await first.TryAsync($"{Path}/approve", new ApproveRefund(row.Id))).ShouldBe([RefundErrorCodes.SecondPersonNeeded]);
        (await first.TryAsync(Path, Ask(trip, 100_001))).ShouldBe([RefundErrorCodes.TooMuch]);

        (await second.DoAsync<RefundRow>($"{Path}/approve", new ApproveRefund(row.Id))).State.ShouldBe(RefundState.Sending);
        (await second.TryAsync($"{Path}/approve", new ApproveRefund(row.Id))).ShouldBe([RefundErrorCodes.AlreadyDecided]);
        (await second.TryAsync($"{Path}/stop", new StopRefund(row.Id, Reason))).ShouldBe([RefundErrorCodes.AlreadyDecided]);
        await app.SendMoneyAsync();

        app.Heard!.Of<RefundFinished>().ShouldHaveSingleItem().Paisa.ShouldBe(500_000);
    }

    [Fact]
    public async Task A_stopped_refund_leaves_the_money_free_for_another()
    {
        await using var app = await StartAsync();
        var trip = await PaidTripAsync(app, 600_000);
        using var first = Giver(app);
        using var second = app.SignIn(Permissions.ApproveMoney);
        var row = await first.DoAsync<RefundRow>(Path, Ask(trip, 600_000));

        (await second.TryAsync($"{Path}/stop", new StopRefund(row.Id, null))).ShouldBe([RequestErrorCodes.Required]);
        (await second.DoAsync<RefundRow>($"{Path}/stop", new StopRefund(row.Id, Reason))).State.ShouldBe(RefundState.Stopped);

        (await first.TryAsync(Path, Ask(trip, 600_000))).ShouldBeEmpty();
        app.Heard!.Of<RefundFinished>().ShouldBeEmpty();
    }

    [Fact]
    public async Task Cash_goes_to_the_place_where_the_person_gets_money()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(20_000, 0, 2_000, 0, 0));
        await app.FinishAsync(trip);
        using var team = Giver(app);

        (await team.DoAsync<RefundRow>(Path, Ask(trip, 15_000))).Route.ShouldBe(RefundRoute.Place);
        (await team.TryAsync(Path, Ask(trip, 5_001))).ShouldBe([RefundErrorCodes.TooMuch]);

        (await app.StandOfAsync(trip.PayerId)).ShouldBe((15_000, 0));
        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((0, 2_000));
        app.Heard!.Of<RefundFinished>().ShouldHaveSingleItem().GoesToPayouts.ShouldBeTrue();
    }

    [Fact]
    public async Task What_the_company_refuses_goes_to_the_payouts_of_the_person()
    {
        await using var app = await StartAsync();
        var trip = await PaidTripAsync(app, 20_000);
        using var team = Giver(app);
        await team.DoAsync<RefundRow>(Path, Ask(trip, 5_000));

        await app.UseAsync(services => services.GetRequiredService<IUnitOfWork>().ExecuteAsync(
            async token =>
            {
                (await services.GetRequiredService<PaymentsContext>().Set<Transfer>()
                    .SingleAsync(transfer => transfer.Kind == TransferKind.Refund, token)).End(isSent: false, null, app.Clock.GetUtcNow());
                return Result.Success(Unit.Value);
            },
            keepChangesOnFailure: false,
            Token));

        (await team.SeeAsync<Page<RefundRow>>($"{Path}?state=Moved")).Items.ShouldHaveSingleItem().Paisa.ShouldBe(5_000);
        (await app.StandOfAsync(trip.PayerId)).ShouldBe((5_000, 0));
        app.Heard!.Of<RefundFinished>().ShouldHaveSingleItem().GoesToPayouts.ShouldBeTrue();
    }

    [Fact]
    public async Task A_refund_before_the_trip_is_booked_comes_from_its_own_money()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(20_000, 0, 0, 0, 0), isCash: false);
        await app.PayAsync(trip.PayerId, trip.OrderId, 20_000);
        using var team = Giver(app);

        await team.DoAsync<RefundRow>(Path, Ask(trip, 20_000));
        await app.SendMoneyAsync();

        (await app.SumAsync(Purpose.Orders)).ShouldBe(0);
        (await app.SumAsync(Purpose.Goodwill)).ShouldBe(0);
    }

    [Fact]
    public async Task A_bank_transfer_goes_back_through_the_bank_and_its_line_proves_it()
    {
        await using var app = await StartAsync();
        var (person, order) = (Guid.NewGuid(), Guid.NewGuid());
        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(
            new ChargeWanted("pass", order, person, 50_000, app.Clock.GetUtcNow().AddMinutes(30)));
        using var customer = app.CreateClient();
        app.SignedIn.Use(customer, person);
        var chosen = await customer.DoAsync<ChargeView>("/charges/pay", new PayCharge("pass", order, "bank"));
        using var team = app.SignIn(Permissions.ViewMoney, Permissions.ManageBankList, Permissions.GiveRefunds);
        await AddAsync(team, $"2026-12-30,B-1,{chosen.Bank!.Reference},500,");
        var row = await team.DoAsync<RefundRow>(Path, new AskRefund("pass", order, person, 50_000, Reason));
        row.Route.ShouldBe(RefundRoute.ByHand);
        await AddAsync(team, "2026-12-31,B-2,back,,500", "2026-12-31,B-3,back,,499");
        var lines = (await team.SeeAsync<Page<BankLineRow>>("/admin/bank-lines?state=Open")).Items;

        (await MatchAsync(team, lines[1].Id, row.Id)).ShouldBe([BankErrorCodes.OtherAmount]);
        (await MatchAsync(team, lines[0].Id, Guid.NewGuid())).ShouldBe([RefundErrorCodes.Unknown]);
        (await MatchAsync(team, lines[0].Id, row.Id)).ShouldBeEmpty();
        (await MatchAsync(team, lines[0].Id, row.Id)).ShouldBe([RefundErrorCodes.NotByHand]);

        (await app.SumAsync(Purpose.Sales)).ShouldBe(0);
        (await app.SumAsync(Purpose.Company)).ShouldBe(100);
    }

    [Fact]
    public async Task Nobody_gives_money_to_themselves_or_without_the_right()
    {
        await using var app = await StartAsync();
        using var member = app.CreateClient();
        var account = app.SignedIn.Add(member, Permissions.GiveRefunds, Permissions.ApproveMoney);
        var trip = app.Trip(new OrderParts(900_000, 0, 0, 0, 0)) with { PayerId = account };
        await app.FinishAsync(trip);

        (await member.TryAsync(Path, Ask(trip, 1_000))).ShouldBe([RefundErrorCodes.SecondPersonNeeded]);
        using var other = Giver(app);
        var row = await other.DoAsync<RefundRow>(Path, Ask(trip, 900_000));
        (await member.TryAsync($"{Path}/approve", new ApproveRefund(row.Id))).ShouldBe([RefundErrorCodes.SecondPersonNeeded]);
        (await other.TryAsync($"{Path}/approve", new ApproveRefund(row.Id))).ShouldBe([RequestErrorCodes.NotAllowed]);
        (await member.TryAsync($"{Path}/approve", new ApproveRefund(Guid.NewGuid()))).ShouldBe([RefundErrorCodes.Unknown]);
        using var customer = app.SignIn();
        (await customer.GetAsync(Path, Token)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_wrong_wish_is_refused()
    {
        await using var app = await StartAsync();
        using var team = Giver(app);
        var trip = app.Trip(new OrderParts(20_000, 0, 0, 0, 0));

        (await team.TryAsync(Path, Ask(trip, 1_000))).ShouldBe([RefundErrorCodes.NothingPaid]);
        (await team.TryAsync(Path, Ask(trip, 0))).ShouldBe([RequestErrorCodes.OutOfRange]);
        (await team.TryAsync(Path, Ask(trip, 1_000) with { Reason = " " })).ShouldBe([RequestErrorCodes.Required]);
        await app.FinishAsync(trip);
        (await team.TryAsync(Path, Ask(trip, 1_000) with { PersonId = Guid.NewGuid() })).ShouldBe([RefundErrorCodes.NothingPaid]);
    }

    private static AskRefund Ask(OrderFinished trip, long paisa) => new("trip", trip.OrderId, trip.PayerId, paisa, Reason);

    private static HttpClient Giver(PaymentsApp app) => app.SignIn(Permissions.ViewMoney, Permissions.GiveRefunds);

    private static Task AddAsync(HttpClient team, params string[] rows) => team.DoAsync<BankListAnswer>(
        "/admin/bank-lines", new AddBankList("list.csv", string.Join('\n', ["Date,Reference,Details,Credit,Debit", .. rows])));

    private static Task<string[]> MatchAsync(HttpClient team, Guid line, Guid refund) =>
        team.TryAsync("/admin/bank-lines/match-refund", new MatchRefund(line, refund));

    private static async Task<OrderFinished> PaidTripAsync(PaymentsApp app, long paisa)
    {
        var trip = app.Trip(new OrderParts(paisa, 0, 0, 0, 0), isCash: false);
        await app.PayAsync(trip.PayerId, trip.OrderId, paisa);
        await app.FinishAsync(trip);
        return trip;
    }

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        return app;
    }
}
