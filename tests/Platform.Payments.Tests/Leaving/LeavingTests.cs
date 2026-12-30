using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Accounts.Contracts.Events;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Access;
using Platform.Payments.Application.Bank;
using Platform.Payments.Application.Payouts;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Cards;
using Platform.Payments.Domain.Leaving;
using Platform.Payments.Domain.Payouts;
using Platform.Payments.Infrastructure.Leaving;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Tests.Running;
using Platform.Persistence;
using Platform.Testing;

namespace Platform.Payments.Tests.Leaving;

public sealed class LeavingTests(Containers containers)
{
    private const string Good = "01712345678";
    private readonly Guid _rider = Guid.NewGuid();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Money_below_the_limit_is_still_paid_and_then_the_number_goes()
    {
        await using var app = await StartAsync(Good);
        await RewardAsync(app, 100);

        await CloseAsync(app);
        await CloseAsync(app);
        (await PlacesAsync(app)).ShouldBe(1);
        await app.SendMoneyAsync();
        await LookAsync(app);

        (await app.StandOfAsync(_rider)).ShouldBe((0, 0));
        (await PlacesAsync(app)).ShouldBe(0);
        (await StateAsync(app)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Nothing_owed_ends_at_once_and_nothing_new_can_be_added()
    {
        await using var app = await StartAsync(Good);
        await CloseAsync(app);

        (await PlacesAsync(app)).ShouldBe(0);
        (await StateAsync(app)).ShouldNotBeNull();
        using var rider = SignIn(app);
        (await rider.TryAsync("/payout-places", Place(Good))).ShouldBe([PayoutErrorCodes.AccountClosed]);
        await RewardAsync(app, 100);
        await LookAsync(app);
        (await app.StandOfAsync(_rider)).OwedTo.ShouldBe(100);
    }

    [Fact]
    public async Task A_new_number_is_waited_for_and_a_refused_one_ends_it()
    {
        await using var app = await StartAsync("01712340000", waits: false);
        await RewardAsync(app, 9_000);
        await CloseAsync(app);
        (await StateAsync(app)).ShouldBeNull();

        app.Clock.Move(TimeSpan.FromHours(25));
        await LookAsync(app);
        (await StateAsync(app)).ShouldBeNull();
        await app.SendMoneyAsync();
        await LookAsync(app);

        (await StateAsync(app)).ShouldNotBeNull();
        (await PlacesAsync(app)).ShouldBe(0);
        (await app.StandOfAsync(_rider)).OwedTo.ShouldBe(9_000);
    }

    [Fact]
    public async Task Money_that_is_being_checked_is_waited_for_but_not_forever()
    {
        await using var app = await StartAsync(Good);
        var trip = app.Trip(new OrderParts(10_000, 10_000, 0, 0, 0)) with { EarnerId = _rider, WaitsForCheck = true };
        await app.FinishAsync(trip);
        await CloseAsync(app);
        (await StateAsync(app)).ShouldBeNull();

        await app.HearAsync<OrderClearedConsumer, OrderCleared>(new OrderCleared(trip.Kind, trip.OrderId));
        await LookAsync(app);
        await app.SendMoneyAsync();
        await LookAsync(app);
        (await StateAsync(app)).ShouldNotBeNull();
        (await app.StandOfAsync(_rider)).ShouldBe((0, 0));

        var other = Guid.NewGuid();
        await app.FinishAsync(trip with { OrderId = Guid.NewGuid(), EarnerId = other });
        await app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(other, app.Clock.GetUtcNow()));
        app.Clock.Move(TimeSpan.FromDays(60));
        await LookAsync(app);
        (await ReadAsync(app, context => context.Set<ClosedAccount>().CountAsync(account => account.EndedAt == null, Token))).ShouldBe(0);
    }

    [Fact]
    public async Task A_card_that_is_saved_after_leaving_goes_again()
    {
        await using var app = await StartAsync(Good);
        var order = Guid.NewGuid();
        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(
            new ChargeWanted("trip", order, _rider, 10_000, app.Clock.GetUtcNow().AddMinutes(30)));
        using var rider = SignIn(app);
        var charge = await rider.DoAsync<Application.Charges.ChargeView>(
            "/charges/pay", new Application.Charges.PayCharge("trip", order, "card") { KeepsCard = true });
        await CloseAsync(app);
        await app.PlayAsync(charge, PretendDeed.Pay);
        app.Clock.Move(TimeSpan.FromMinutes(2));
        await app.AskCompanyAsync();

        (await ReadAsync(app, context => context.Set<SavedCard>().Select(card => card.RemovedAt != null).ToListAsync(Token)))
            .ShouldBe([true]);
    }

    [Fact]
    public async Task After_the_years_nothing_personal_is_left()
    {
        await using var app = await StartAsync(Good);
        await RewardAsync(app, 100);
        await CloseAsync(app);
        await app.SendMoneyAsync();
        await LookAsync(app);
        using var team = app.SignIn(Permissions.ManageBankList);
        await team.DoAsync<BankListAnswer>(
            "/admin/bank-lines", new AddBankList("list.csv", "Date,Reference,Details,Credit,Debit\n2026-12-30,B-1,RAHIM UDDIN,500,"));
        await CleanAsync(app);
        (await LeftAsync(app)).ShouldBe((1, 1, 1));

        app.Clock.Move(TimeSpan.FromDays(366 * 6));
        await CleanAsync(app);

        (await LeftAsync(app)).ShouldBe((0, 0, 0));
        (await app.StandOfAsync(_rider)).ShouldBe((0, 0));
    }

    private static Task<(int Texts, int Digits, int Accounts)> LeftAsync(PaymentsApp app) => ReadAsync(app, async context => (
        await context.Set<BankLine>().CountAsync(line => line.Text != "", Token),
        await context.Set<Payout>().CountAsync(payout => payout.LastDigits != null, Token),
        await context.Set<ClosedAccount>().CountAsync(Token)));

    private static AddPayoutPlace Place(string number) => new("bkash", number, "Rahim Uddin", null);

    private static Task<T> ReadAsync<T>(PaymentsApp app, Func<PaymentsContext, Task<T>> read) =>
        app.UseAsync(services => read(services.GetRequiredService<PaymentsContext>()));

    private static Task CleanAsync(PaymentsApp app) =>
        app.Services.GetServices<IHostedService>().OfType<CleaningService>().Single().RunOnceAsync(Token);

    private static Task LookAsync(PaymentsApp app) =>
        app.Services.GetServices<IHostedService>().OfType<LeavingWatch>().Single().RunOnceAsync(Token);

    private Task<int> PlacesAsync(PaymentsApp app) =>
        ReadAsync(app, context => context.Set<PayoutPlace>().CountAsync(place => place.AccountId == _rider, Token));

    private Task<DateTimeOffset?> StateAsync(PaymentsApp app) => ReadAsync(app, context =>
        context.Set<ClosedAccount>().Where(account => account.Id == new ClosedAccountId(_rider)).Select(account => account.EndedAt)
            .SingleAsync(Token));

    private Task CloseAsync(PaymentsApp app) =>
        app.HearAsync<LeavingConsumer, AccountDeleted>(new AccountDeleted(_rider, app.Clock.GetUtcNow()));

    private Task RewardAsync(PaymentsApp app, long paisa) => app.HearAsync<RewardGivenConsumer, RewardGiven>(
        new RewardGiven(Guid.NewGuid(), _rider, paisa, app.Clock.GetUtcNow()));

    private HttpClient SignIn(PaymentsApp app)
    {
        var client = app.CreateClient();
        app.SignedIn.Use(client, _rider);
        return client;
    }

    private async Task<PaymentsApp> StartAsync(string number, bool waits = true)
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        using var rider = SignIn(app);
        await rider.DoAsync<OwnPlaces>("/payout-places", Place(number));
        app.Clock.Move(waits ? TimeSpan.FromHours(25) : TimeSpan.Zero);
        return app;
    }
}
