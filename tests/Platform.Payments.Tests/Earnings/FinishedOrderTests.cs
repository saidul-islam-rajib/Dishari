using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Platform.Orders.Contracts.Events;
using Platform.Payments.Domain.Book;
using Platform.Payments.Domain.Refunds;
using Platform.Payments.Infrastructure.Orders;
using Platform.Payments.Infrastructure.Persistence;
using Platform.Payments.Tests.Running;
using Platform.Testing;

namespace Platform.Payments.Tests.Earnings;

public sealed class FinishedOrderTests(Containers containers)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(20_000, 0, 0, 0, 0)]
    [InlineData(20_000, 0, 2_000, 0, 2_000)]
    [InlineData(20_000, 4_000, 0, 4_000, 0)]
    [InlineData(20_000, 20_000, 0, 20_000, 0)]
    [InlineData(20_000, 15_000, 0, 15_000, 0)]
    [InlineData(20_000, 5_000, 2_000, 5_000, 2_000)]
    public async Task A_cash_trip_books_only_what_did_not_change_hands(
        long price, long companyPart, long fee, long owedTo, long owedBy)
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        var trip = app.Trip(new OrderParts(price, companyPart, fee, Tip: 3_000, FineCredit: 0));

        await app.FinishAsync(trip);

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((owedTo, owedBy));
        (await app.SumAsync(Purpose.Cuts)).ShouldBe(-fee);
        (await app.SumAsync(Purpose.CampaignCost)).ShouldBe(companyPart);
    }

    [Theory]
    [InlineData(20_000, 0, 0, 0, 20_000)]
    [InlineData(20_000, 0, 2_000, 0, 18_000)]
    [InlineData(20_000, 4_000, 0, 0, 20_000)]
    [InlineData(20_000, 15_000, 0, 0, 20_000)]
    [InlineData(20_000, 4_000, 2_000, 1_500, 19_500)]
    public async Task A_digital_trip_gives_the_rider_the_normal_price(
        long price, long companyPart, long fee, long tip, long earned)
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(price, companyPart, fee, tip, FineCredit: 0), isCash: false);
        await app.PayAsync(trip.PayerId, trip.OrderId, price - companyPart + tip);

        await app.FinishAsync(trip);

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((earned, 0));
        (await app.SumAsync(Purpose.Orders)).ShouldBe(0);
        (await app.SumAsync(Purpose.Cuts)).ShouldBe(-fee);
    }

    [Fact]
    public async Task A_free_trip_needs_no_payment_and_its_cut_comes_off()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        var campaign = Guid.NewGuid();
        var trip = app.Trip(new OrderParts(20_000, 20_000, 2_000, 0, 0), isCash: false) with { CampaignId = campaign };

        await app.FinishAsync(trip);

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((18_000, 0));
        (await app.SumAsync(Purpose.CampaignCost, campaign)).ShouldBe(20_000);
    }

    [Fact]
    public async Task The_same_trip_told_often_and_at_once_counts_once()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        var trip = app.Trip(new OrderParts(20_000, 5_000, 2_000, 0, 0));

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => app.FinishAsync(trip)));
        await app.FinishAsync(trip with { Parts = new OrderParts(90_000, 5_000, 9_000, 0, 0) });

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((5_000, 2_000));
    }

    [Fact]
    public async Task An_unpaid_trip_waits_until_everybody_has_paid()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(20_000, 0, 0, 0, 0), isCash: false);
        await app.FinishAsync(trip);
        (await app.StandOfAsync(trip.EarnerId)).OwedTo.ShouldBe(0);

        await app.PayAsync(trip.PayerId, trip.OrderId, 12_000);
        (await app.StandOfAsync(trip.EarnerId)).OwedTo.ShouldBe(0);
        await app.PayAsync(Guid.NewGuid(), trip.OrderId, 8_000);

        (await app.StandOfAsync(trip.EarnerId)).OwedTo.ShouldBe(20_000);
        (await app.SumAsync(Purpose.Orders)).ShouldBe(0);
    }

    [Fact]
    public async Task What_was_paid_too_much_goes_back()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(9_000, 0, 0, 0, 0), isCash: false);
        await app.PayAsync(trip.PayerId, trip.OrderId, 12_000);

        await app.FinishAsync(trip);
        await app.SendMoneyAsync();

        (await app.StandOfAsync(trip.EarnerId)).OwedTo.ShouldBe(9_000);
        (await RefundsAsync(app)).ShouldBe([(RefundCause.PaidTooMuch, RefundState.Sent, 3_000)]);
        (await app.SumAsync(Purpose.Orders)).ShouldBe(0);
    }

    [Fact]
    public async Task A_trip_that_ended_in_cash_gives_the_digital_money_back()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(9_000, 0, 1_000, 0, 0));
        await app.PayAsync(trip.PayerId, trip.OrderId, 9_000);

        await app.FinishAsync(trip);
        await app.SendMoneyAsync();

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((0, 1_000));
        (await RefundsAsync(app)).ShouldBe([(RefundCause.PaidTooMuch, RefundState.Sent, 9_000)]);
    }

    [Fact]
    public async Task Money_that_went_back_in_part_is_not_paid_back_again()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(9_000, 0, 0, 0, 0), isCash: false);
        await app.PayAsync(trip.PayerId, trip.OrderId, 12_000);
        await app.FinishAsync(trip);

        await app.HearAsync<ChargeWithdrawnConsumer, ChargeWithdrawn>(new ChargeWithdrawn("trip", trip.OrderId, trip.PayerId));

        (await RefundsAsync(app)).Sum(refund => refund.Paisa).ShouldBe(12_000);
    }

    [Fact]
    public async Task An_unusual_trip_waits_until_the_team_has_decided()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        var trip = app.Trip(new OrderParts(20_000, 20_000, 0, 0, 0), isCash: false) with { WaitsForCheck = true };
        await app.FinishAsync(trip);
        (await app.StandOfAsync(trip.EarnerId)).OwedTo.ShouldBe(0);

        var cleared = new OrderCleared("trip", trip.OrderId);
        await app.HearAsync<OrderClearedConsumer, OrderCleared>(cleared);
        await app.HearAsync<OrderClearedConsumer, OrderCleared>(cleared);
        await app.HearAsync<OrderRefusedConsumer, OrderRefused>(new OrderRefused("trip", trip.OrderId));

        (await app.StandOfAsync(trip.EarnerId)).OwedTo.ShouldBe(20_000);
    }

    [Fact]
    public async Task A_trip_that_was_not_real_pays_nobody_and_gives_the_money_back()
    {
        await using var app = await StartAsync();
        var trip = app.Trip(new OrderParts(20_000, 5_000, 2_000, 0, 0), isCash: false) with { WaitsForCheck = true };
        await app.PayAsync(trip.PayerId, trip.OrderId, 15_000);
        await app.FinishAsync(trip);

        await app.HearAsync<OrderRefusedConsumer, OrderRefused>(new OrderRefused("trip", trip.OrderId));
        await app.SendMoneyAsync();

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((0, 0));
        (await RefundsAsync(app)).ShouldBe([(RefundCause.NotReal, RefundState.Sent, 15_000)]);
        (await app.SumAsync(Purpose.Orders)).ShouldBe(0);
        (await app.SumAsync(Purpose.CampaignCost)).ShouldBe(0);
    }

    [Theory]
    [InlineData(-1, 0, 0, 0, 0)]
    [InlineData(100, 60, 0, 0, 50)]
    [InlineData(100, 0, 101, 0, 0)]
    [InlineData(100, 0, 0, -5, 0)]
    [InlineData(long.MaxValue, 0, 0, 0, 0)]
    public async Task Parts_that_do_not_fit_are_refused(long price, long companyPart, long fee, long tip, long fineCredit)
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        var trip = app.Trip(new OrderParts(price, companyPart, fee, tip, fineCredit));

        await Should.ThrowAsync<ArgumentException>(() => app.FinishAsync(trip));

        (await app.StandOfAsync(trip.EarnerId)).ShouldBe((0, 0));
    }

    [Fact]
    public async Task A_decision_about_an_unknown_trip_is_not_swallowed()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };

        await Should.ThrowAsync<InvalidOperationException>(() =>
            app.HearAsync<OrderClearedConsumer, OrderCleared>(new OrderCleared("trip", Guid.NewGuid())));
    }

    [Fact]
    public async Task A_reward_is_booked_once()
    {
        await using var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        var reward = new RewardGiven(Guid.NewGuid(), Guid.NewGuid(), 1_000_000, app.Clock.GetUtcNow());

        await app.HearAsync<RewardGivenConsumer, RewardGiven>(reward);
        await app.HearAsync<RewardGivenConsumer, RewardGiven>(reward);

        (await app.StandOfAsync(reward.EarnerId)).ShouldBe((1_000_000, 0));
    }

    private static Task<(RefundCause Cause, RefundState State, long Paisa)[]> RefundsAsync(PaymentsApp app) =>
        app.UseAsync(async services =>
            (await services.GetRequiredService<PaymentsContext>().Set<Refund>().AsNoTracking().ToListAsync(Token))
                .Select(refund => (refund.Cause, refund.State, refund.Paisa)).ToArray());

    private async Task<PaymentsApp> StartAsync()
    {
        var app = new PaymentsApp(containers) { Heard = new HeardEvents() };
        await app.OpenCompanyAsync();
        return app;
    }
}
