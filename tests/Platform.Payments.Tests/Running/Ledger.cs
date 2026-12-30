using Platform.Testing;
using Microsoft.Extensions.DependencyInjection;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application.Book;
using Platform.Payments.Application.Charges;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Pretend;

namespace Platform.Payments.Tests.Running;

internal static class Ledger
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static Task<long> SumAsync(this PaymentsApp app, Purpose purpose, Guid? owner = null) => app.UseAsync(services =>
        services.GetRequiredService<IBookStore>().SumAsync(new Pot(purpose, owner), Token));

    public static async Task<(long OwedTo, long OwedBy)> StandOfAsync(this PaymentsApp app, Guid person) =>
        (-await app.SumAsync(Purpose.OwedToPerson, person), await app.SumAsync(Purpose.OwedByPerson, person));

    public static OrderFinished Trip(
        this PaymentsApp app, OrderParts parts, bool isCash = true, params CollectedFine[] fines) => new(
            "trip",
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            app.Clock.GetUtcNow(),
            isCash,
            parts,
            fines,
            CampaignId: null,
            WaitsForCheck: false);

    public static Task FinishAsync(this PaymentsApp app, OrderFinished finished) =>
        app.HearAsync<OrderFinishedConsumer, OrderFinished>(finished);

    public static async Task PayAsync(
        this PaymentsApp app, Guid person, Guid order, long paisa, string kind = "trip", string way = "bkash")
    {
        await app.HearAsync<ChargeWantedConsumer, ChargeWanted>(
            new ChargeWanted(kind, order, person, paisa, app.Clock.GetUtcNow().AddMinutes(30)));
        using var customer = app.CreateClient();
        app.SignedIn.Use(customer, person);
        await app.PayOpenAsync(customer, kind, order, way);
    }

    public static async Task PayOpenAsync(
        this PaymentsApp app, HttpClient customer, string kind, Guid order, string way = "bkash")
    {
        await app.PlayAsync(await customer.DoAsync<ChargeView>("/charges/pay", new PayCharge(kind, order, way)), PretendDeed.Pay);
        app.Clock.Move(TimeSpan.FromSeconds(5));
        (await customer.DoAsync<ChargeView>($"/charges/{kind}/{order}/look", new { })).State.ShouldBe(ChargeState.Paid);
    }
}
