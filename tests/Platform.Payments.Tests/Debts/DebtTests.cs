using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Application;
using Platform.Payments.Application.Charges;
using Platform.Payments.Application.Debts;
using Platform.Payments.Contracts.Events;
using Platform.Payments.Domain.Charges;
using Platform.Payments.Domain.Debts;
using Platform.Payments.Infrastructure.Debts;
using Platform.Payments.Infrastructure.Pretend;
using Platform.Payments.Tests.Running;
using Platform.Testing;

namespace Platform.Payments.Tests.Debts;

public sealed class DebtTests(Containers containers)
{
    private const string Path = "/fees-owed";

    [Fact]
    public async Task Cash_trips_stop_exactly_at_the_limit_and_open_right_after_payment()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);
        await OweAsync(app, 49_999);
        app.Heard!.Of<FeeDebtChanged>().ShouldBeEmpty();
        (await rider.SeeAsync<FeesOwed>(Path)).ShouldBe(new FeesOwed(49_999, 50_000, false, null));

        await OweAsync(app, 1);
        app.Heard.Of<FeeDebtChanged>().ShouldHaveSingleItem().IsOver.ShouldBeTrue();
        app.Heard.KeysOf<FeeDebtChanged>().ShouldBe([app.Payer.ToString()]);

        var charge = await rider.DoAsync<ChargeView>($"{Path}/pay", new { });
        (charge.Kind, charge.Paisa).ShouldBe(("fee_owed", 50_000));
        await app.PayOpenAsync(rider, charge.Kind, charge.OrderId);

        app.Heard.Of<FeeDebtChanged>().Select(change => change.IsOver).ShouldBe([true, false]);
        (await rider.SeeAsync<FeesOwed>(Path)).ShouldBe(new FeesOwed(0, 50_000, false, null));
        (await rider.TryAsync($"{Path}/pay", new { })).ShouldBe([DebtErrorCodes.NothingOwed]);
    }

    [Fact]
    public async Task Asking_twice_gives_the_same_charge_until_the_debt_changes()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);
        await OweAsync(app, 10_000);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => rider.DoAsync<ChargeView>($"{Path}/pay", new { })));
        var order = answers.Select(answer => answer.OrderId).Distinct().ShouldHaveSingleItem();
        (await rider.SeeAsync<FeesOwed>(Path)).OrderId.ShouldBe(order);

        await OweAsync(app, 5_000);
        var next = await rider.DoAsync<ChargeView>($"{Path}/pay", new { });
        (next.OrderId == order, next.Paisa).ShouldBe((false, 15_000));
        (await rider.SeeAsync<ChargeView>($"/charges/fee_owed/{order}")).State.ShouldBe(ChargeState.Withdrawn);
    }

    [Fact]
    public async Task While_a_payment_is_on_its_way_no_second_one_opens()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);
        await OweAsync(app, 10_000);
        var charge = await rider.DoAsync<ChargeView>($"{Path}/pay", new { });
        var started = await rider.DoAsync<ChargeView>("/charges/pay", new PayCharge(charge.Kind, charge.OrderId, "bkash"));
        await app.PlayAsync(started, PretendDeed.Wait);
        app.Clock.Move(TimeSpan.FromSeconds(5));
        await rider.DoAsync<ChargeView>($"/charges/fee_owed/{charge.OrderId}/look", new { });
        await OweAsync(app, 5_000);

        var same = await rider.DoAsync<ChargeView>($"{Path}/pay", new { });

        (same.OrderId, same.Paisa, same.IsWaiting).ShouldBe((charge.OrderId, 10_000, true));
    }

    [Fact]
    public async Task A_payment_for_an_old_charge_goes_back()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);
        await OweAsync(app, 10_000);
        var old = await rider.DoAsync<ChargeView>($"{Path}/pay", new { });
        var started = await rider.DoAsync<ChargeView>("/charges/pay", new PayCharge(old.Kind, old.OrderId, "bkash"));
        await OweAsync(app, 5_000);
        var next = await rider.DoAsync<ChargeView>($"{Path}/pay", new { });

        await app.PlayAsync(started, PretendDeed.Pay);
        app.Clock.Move(TimeSpan.FromSeconds(5));
        await rider.DoAsync<ChargeView>($"/charges/fee_owed/{old.OrderId}/look", new { });
        await app.PayOpenAsync(rider, next.Kind, next.OrderId);
        await app.SendMoneyAsync();

        (await app.StandOfAsync(app.Payer)).ShouldBe((0, 0));
    }

    [Fact]
    public async Task A_new_limit_counts_for_everybody()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);
        await OweAsync(app, 30_000);
        await LookAsync(app);
        app.Heard!.Of<FeeDebtChanged>().ShouldBeEmpty();

        await app.SetAsync(PaymentsSettings.DebtLimit, "300");
        await LookAsync(app);
        await LookAsync(app);
        app.Heard.Of<FeeDebtChanged>().ShouldHaveSingleItem().IsOver.ShouldBeTrue();

        await app.SetAsync(PaymentsSettings.DebtLimit, "301");
        await LookAsync(app);
        app.Heard.Of<FeeDebtChanged>().Select(change => change.IsOver).ShouldBe([true, false]);
    }

    [Fact]
    public async Task With_a_limit_of_nothing_a_rider_without_debt_may_still_ride()
    {
        await using var app = await StartAsync();
        using var rider = Rider(app);
        await app.SetAsync(PaymentsSettings.DebtLimit, "0");

        (await rider.SeeAsync<FeesOwed>(Path)).IsOver.ShouldBeFalse();
        await OweAsync(app, 1);
        (await rider.SeeAsync<FeesOwed>(Path)).IsOver.ShouldBeTrue();
    }

    private static HttpClient Rider(PaymentsApp app)
    {
        var rider = app.CreateClient();
        app.Payer = app.SignedIn.Add(rider);
        return rider;
    }

    private static Task OweAsync(PaymentsApp app, long paisa) =>
        app.FinishAsync(app.Trip(new OrderParts(60_000, 0, paisa, 0, 0)) with { EarnerId = app.Payer });

    private static Task LookAsync(PaymentsApp app) => app.Services.GetServices<IHostedService>().OfType<DebtWatch>().Single()
        .RunOnceAsync(TestContext.Current.CancellationToken);

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        return app;
    }
}
